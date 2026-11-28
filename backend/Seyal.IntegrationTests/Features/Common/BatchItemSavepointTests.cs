using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Features.Common;

public class BatchItemSavepointTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeferredAssignmentOverlap_FailsItemBeforeBatchCommit()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var assignment = await db.EmployeeAssignments.SingleAsync(a => a.EmployeeId == DefaultEmployeeId);
            var response = new BatchOperationResponse { TotalProcessed = 2 };
            await using var transaction = await db.Database.BeginTransactionAsync();

            await using (var item = await BatchItemSavepoint.BeginAsync(db, response, 0, default))
            {
                db.EmployeeAssignments.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                        BranchId = DefaultBranchId,
                        EffectiveFrom = assignment.EffectiveFrom.AddDays(1)
                    });
                (await item.SaveAsync(default)).ShouldBeFalse();
            }
            response.Failed.ShouldHaveSingleItem().Status.ShouldBe(409);
            db.ChangeTracker.HasChanges().ShouldBeFalse();

            await using (var item = await BatchItemSavepoint.BeginAsync(db, response, 1, default))
            {
                db.EarningComponents.Add(
                    new() { OrganizationId = DefaultOrganizationId, DisplayName = "After overlap" });
                (await item.SaveAsync(default)).ShouldBeTrue();
            }
            await transaction.CommitAsync();
            (await db.EmployeeAssignments.AsNoTracking().CountAsync(a => a.EmployeeId == DefaultEmployeeId))
                .ShouldBe(1);
            (await db.EarningComponents.AsNoTracking().CountAsync(c => c.DisplayName == "After overlap")).ShouldBe(1);
        });
    }

    [Fact]
    public async Task FiveHundredItems_UseOneTransactionAndOneCommit()
    {
        await ExecuteDbContextAsync(async source =>
        {
            var counter = new TransactionCounter();
            var options = new DbContextOptionsBuilder<AppDbContext>(
                              (DbContextOptions<AppDbContext>)source.GetService<IDbContextOptions>())
                          .AddInterceptors(counter).Options;
            await using var db = new AppDbContext(options, timeProvider: source.Clock)
            {
                CurrentOrganizationId = source.CurrentOrganizationId
            };
            var entities = Enumerable.Range(0, 500).Select(i => new EarningComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = $"Component_{i}"
            }).ToList();
            var response = new BatchOperationResponse
            {
                TotalProcessed = entities.Count,
                Successful = Enumerable.Range(0, entities.Count)
                                       .Select(i => new BatchSuccess { Index = i, Status = 201 }).ToList()
            };
            await BatchSaveHelper.SaveCreatedAsync(db, response, entities, default);
            counter.Starts.ShouldBe(1);
            counter.Commits.ShouldBe(1);
            response.Successful.Count.ShouldBe(500);
            response.Failed.ShouldBeEmpty();
            (await db.EarningComponents.AsNoTracking().CountAsync(c => c.DisplayName.StartsWith("Component_")))
                .ShouldBe(500);
        });
    }

    [Fact]
    public async Task ConcurrencyFailure_RestoresPreloadedGraphAndDiscardsDependentAndAuditWrites()
    {
        var role = new Role
        {
            OrganizationId = DefaultOrganizationId, Name = "Original",
            Permissions = [new() { PermissionName = AppPermissions.EmployeesManage }]
        };
        await ExecuteDbContextAsync(async db =>
        {
            db.Roles.Add(role);
            await db.SaveChangesAsync();
        });
        await ExecuteDbContextAsync(async db =>
        {
            var tracked = await db.Roles.Include(r => r.Permissions).SingleAsync(r => r.Id == role.Id);
            var permission = tracked.Permissions.Single();
            var response = new BatchOperationResponse { TotalProcessed = 2 };
            await using var transaction = await db.Database.BeginTransactionAsync();

            await using (var item = await BatchItemSavepoint.BeginAsync(db, response, 0, default))
            {
                tracked.Name = "Failed name";
                db.AuditLogs.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EntityType = nameof(Role),
                        EntityId = role.Id.ToString(),
                        ActionType = AuditActionType.Updated, Changes = "{}"
                    });
                db.Entry(tracked).Property(r => r.xmin).OriginalValue = 0;
                db.RolePermissions.Remove(permission);
                db.RolePermissions.Add(new() { Role = tracked, PermissionName = AppPermissions.LeavesManage });
                response.Successful.Add(new() { Index = 0, Id = tracked.Id, Status = 200 });
                (await item.SaveAsync(default)).ShouldBeFalse();
            }
            tracked.Name.ShouldBe("Original");
            tracked.Permissions.ShouldHaveSingleItem().ShouldBeSameAs(permission);
            permission.DeletedAt.ShouldBeNull();
            db.ChangeTracker.HasChanges().ShouldBeFalse();
            response.Successful.ShouldBeEmpty();
            response.Failed.ShouldHaveSingleItem().Status.ShouldBe(412);

            // Use the same preloaded CLR object after rollback. No detached-reference lost update.
            await using (var item = await BatchItemSavepoint.BeginAsync(db, response, 1, default))
            {
                tracked.Name = "Successful name";
                db.AuditLogs.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EntityType = nameof(Role),
                        EntityId = role.Id.ToString(),
                        ActionType = AuditActionType.Updated, Changes = "{}"
                    });
                (await item.SaveAsync(default)).ShouldBeTrue();
            }
            await transaction.CommitAsync();
        });
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Roles.AsNoTracking().SingleAsync(r => r.Id == role.Id)).Name.ShouldBe("Successful name");
            var permissions = await db.RolePermissions.AsNoTracking().Where(p => p.RoleId == role.Id).ToListAsync();
            permissions.ShouldHaveSingleItem().PermissionName.ShouldBe(AppPermissions.EmployeesManage);
            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.EntityId == role.Id.ToString())).ShouldBe(1);
        });
    }

    [Fact]
    public async Task ValidationExit_RollsBackEarlierSaveAndRestoresTrackedValues()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var role = new Role { OrganizationId = DefaultOrganizationId, Name = "Original" };
            db.Roles.Add(role);
            await db.SaveChangesAsync();
            await using var transaction = await db.Database.BeginTransactionAsync();
            var response = new BatchOperationResponse();

            await using (await BatchItemSavepoint.BeginAsync(db, response, 0, default))
            {
                role.Name = "Rejected";
                db.AuditLogs.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EntityType = nameof(Role),
                        EntityId = role.Id.ToString(),
                        ActionType = AuditActionType.Updated, Changes = "{}"
                    });
                await db.SaveChangesAsync();

                // A later domain check rejects this item; no successful item save follows.
            }
            role.Name.ShouldBe("Original");
            db.ChangeTracker.HasChanges().ShouldBeFalse();
            await transaction.CommitAsync();
            (await db.Roles.AsNoTracking().SingleAsync(r => r.Id == role.Id)).Name.ShouldBe("Original");
            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.EntityId == role.Id.ToString())).ShouldBe(0);
        });
    }

    [Fact]
    public async Task SaveCreated_DuplicateMiddleItem_DoesNotLeakGeneratedAudits()
    {
        var name = $"Component_{Guid.NewGuid():N}";
        var entities = new List<EarningComponent>
        {
            new() { OrganizationId = DefaultOrganizationId, DisplayName = name },
            new() { OrganizationId = DefaultOrganizationId, DisplayName = name },
            new() { OrganizationId = DefaultOrganizationId, DisplayName = name + "_last" }
        };
        var response = new BatchOperationResponse
        {
            TotalProcessed = 3,
            Successful =
            [
                new() { Index = 0, Status = 201 }, new() { Index = 1, Status = 201 }, new() { Index = 2, Status = 201 }
            ]
        };
        await ExecuteDbContextAsync(db => BatchSaveHelper.SaveCreatedAsync(db, response, entities, default));
        response.Successful.Select(s => s.Index).ShouldBe([0, 2]);
        response.Failed.ShouldHaveSingleItem().Status.ShouldBe(409);
        await ExecuteDbContextAsync(async db =>
        {
            foreach (var success in response.Successful)
            {
                var entity = await db.EarningComponents.AsNoTracking().SingleAsync(c => c.Id == success.Id);
                success.ConcurrencyToken.ShouldBe(entity.xmin.ToString());
            }
            (await db.EarningComponents.AsNoTracking().CountAsync(c => c.DisplayName.StartsWith(name))).ShouldBe(2);
            (await db.AuditLogs.AsNoTracking().CountAsync(a => a.EntityId == entities[1].Id.ToString())).ShouldBe(0);

            // A subsequent save must not resurrect the failed item or its audit.
            await db.SaveChangesAsync();
            (await db.EarningComponents.AsNoTracking().CountAsync(c => c.DisplayName.StartsWith(name))).ShouldBe(2);
        });
    }

    private sealed class TransactionCounter : DbTransactionInterceptor
    {
        public int Starts { get; private set; }
        public int Commits { get; private set; }

        public override ValueTask<DbTransaction> TransactionStartedAsync(DbConnection connection,
                                                                         TransactionEndEventData eventData,
                                                                         DbTransaction result,
                                                                         CancellationToken cancellationToken = default)
        {
            Starts++;

            return ValueTask.FromResult(result);
        }

        public override Task TransactionCommittedAsync(DbTransaction transaction,
                                                       TransactionEndEventData eventData,
                                                       CancellationToken cancellationToken = default)
        {
            Commits++;

            return Task.CompletedTask;
        }
    }
}