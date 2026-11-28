using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using System.Text.Json;
using FastEndpoints;
using Gridify;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Npgsql;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.Attendance.Sessions;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.Designations;
using Seyal.Features.CoreHR.Employees;
using Seyal.Features.CoreHR.Employees.Supervisors;
using Seyal.Features.Files.Attachments;
using Seyal.Features.LeaveManagement;
using Seyal.Features.LeaveManagement.Balances;
using Seyal.Features.LeaveManagement.Requests;
using Seyal.Features.LeaveManagement.Transactions;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;
using FileEntity = Seyal.Domain.Entities.File;

namespace Seyal.IntegrationTests.Endpoints.BranchScoping;

public class BranchScopingGapTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private static readonly GraphCapture GraphCommands = new();

    private Employee Employee(Guid branch, Guid? supervisor = null, DateOnly? joined = null)
        => new()
        {
            OrganizationId = DefaultOrganizationId,
            JoinedAt = joined ?? new(2020, 1, 1),
            Supervisors = supervisor.HasValue
                              ? [new() { OrganizationId = DefaultOrganizationId, SupervisorId = supervisor.Value }]
                              : [],
            User = new()
            {
                OrganizationId = DefaultOrganizationId, ClerkId = Guid.NewGuid().ToString(),
                Email = $"{Guid.NewGuid()}@test.com"
            },
            Assignments =
            [
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = joined ?? new(2020, 1, 1), BranchId = branch
                }
            ]
        };

    [Fact]
    public async Task Lists_WithoutReadPermission_ReturnExactlySelfAndDirectReports()
    {
        var ids = await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Remote", Code = "REM" };
            db.Branches.Add(branch);
            var report = Employee(branch.Id, DefaultEmployeeId);
            var unrelated = Employee(branch.Id);
            db.Employees.AddRange(report, unrelated);
            await db.SaveChangesAsync();
            var people = new[] { DefaultEmployeeId, report.Id, unrelated.Id };
            var today = DateOnly.FromDateTime(App.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime);

            foreach (var id in people)
            {
                db.AttendanceSessions.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EmployeeId = id, Date = today,
                        CheckIn = today.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)
                    });
                db.LeaveRequests.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EmployeeId = id, StartDate = today,
                        EndDate = today, Type = LeaveType.Unpaid, Status = RequestStatus.Pending
                    });
                db.LeaveBalances.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EmployeeId = id, LeaveType = LeaveType.Sick,
                        Balance = 10m
                    });
                db.LeaveTransactions.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EmployeeId = id, LeaveType = LeaveType.Sick,
                        Change = 10m
                    });
            }
            await db.SaveChangesAsync();

            return new[] { DefaultEmployeeId, report.Id }.Order().ToArray();
        });
        var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"));
        var (sessionsResponse, sessions) =
            await client.GETAsync<GetSessionsEndpoint, GetSessionsRequest, Paging<SessionResponse>>(new());
        sessionsResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        sessions.Count.ShouldBe(2);
        sessions.Data.Select(e => e.EmployeeId).Order().ShouldBe(ids);
        var (_, requests) =
            await client.GETAsync<GetRequestsEndpoint, GetRequestsRequest, Paging<EmployeeLeaveRequestResponse>>(new());
        requests.Count.ShouldBe(2);
        requests.Data.Select(e => e.EmployeeId).Order().ShouldBe(ids);
        var (_, balances) =
            await client.GETAsync<GetBalancesEndpoint, GetBalancesRequest, Paging<EmployeeBalanceResponse>>(new());
        balances.Count.ShouldBe(2);
        balances.Data.Select(e => e.EmployeeId).Order().ShouldBe(ids);
        var (_, transactions) =
            await client.GETAsync<GetTransactionsEndpoint, GetTransactionsRequest, Paging<LeaveTransactionResponse>>(
                new());
        transactions.Count.ShouldBe(2);
        transactions.Data.Select(e => e.EmployeeId).Order().ShouldBe(ids);
    }

    [Theory, InlineData(EntityState.Added), InlineData(EntityState.Modified), InlineData(EntityState.Deleted)]
    public async Task OwnedMutation_RequiresOnlyOrganizationAndIntegrity(EntityState state)
    {
        var id = await ExecuteDbContextAsync(async db =>
        {
            var record = new TimeSheet
                { OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = new(2025, 1, 1) };
            db.TimeSheets.Add(record);
            await db.SaveChangesAsync();

            return record.Id;
        });
        await ExecuteDbContextAsync(async source =>
        {
            var actor = new Mock<ICurrentUserService> { CallBase = true };
            actor.SetupGet(u => u.OrganizationId).Returns(DefaultOrganizationId);
            actor.SetupGet(u => u.EmployeeId).Returns(DefaultEmployeeId);
            actor.SetupGet(u => u.IsAuthenticated).Returns(true);
            await using var db = new AppDbContext(
                (DbContextOptions<AppDbContext>)source.GetService<IDbContextOptions>(),
                actor.Object);

            if (state == EntityState.Added)
            {
                db.TimeSheets.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = new(2025, 1, 2)
                    });
            }
            else
            {
                var record = await db.TimeSheets.SingleAsync(t => t.Id == id);
                if (state == EntityState.Deleted)
                    db.TimeSheets.Remove(record);
                else
                    record.Status = AttendanceStatus.Late;
            }
            await db.SaveChangesAsync();
        });
        (await ExecuteDbContextAsync(db => db.TimeSheets.CountAsync())).ShouldBe(
            state switch
            {
                EntityState.Added => 2,
                EntityState.Deleted => 0,
                _ => 1
            });
    }

    [Fact]
    public async Task WorkerMutation_RecordsBranchOwnershipAndOrganizationAudit()
    {
        await ExecuteDbContextAsync(async source =>
        {
            await using var db =
                new AppDbContext((DbContextOptions<AppDbContext>)source.GetService<IDbContextOptions>());
            var record = new TimeSheet
                { OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = new(2025, 1, 1) };
            db.TimeSheets.Add(record);
            db.CurrentOrganizationId = DefaultOrganizationId;
            await db.SaveChangesAsync();
            (await db.AuditLogs.AsNoTracking().SingleAsync(a => a.EntityId == record.Id.ToString())).BranchId
                .ShouldBe(DefaultBranchId);
        });
    }

    [Fact]
    public async Task Attribution_UsesRevisionAndExitDatesButRequestsKeepSubmissionOwner()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var currentBranch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Current", Code = "CUR" };
            var futureBranch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Future", Code = "FUT" };
            db.Branches.AddRange(currentBranch, futureBranch);
            var employee = Employee(DefaultBranchId);
            db.Employees.Add(employee);
            await db.SaveChangesAsync();
            employee.Assignments.Single().EffectiveTo = new(2025, 1, 1);
            db.EmployeeAssignments.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id, BranchId = currentBranch.Id,
                    EffectiveFrom = new(2025, 1, 1), EffectiveTo = new(2028, 1, 1)
                });
            db.EmployeeAssignments.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id, BranchId = futureBranch.Id,
                    EffectiveFrom = new(2028, 1, 1)
                });
            await db.SaveChangesAsync();
            var revision = new SalaryRevision
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id, EffectiveFrom = new(2024, 1, 1),
                PayoutMonth = new(2024, 1, 31)
            };
            var exit = new EmployeeSeparation
                { OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id, LastWorkingDay = new(2029, 1, 1) };
            var leave = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id, StartDate = new(2029, 1, 1),
                EndDate = new(2029, 1, 1)
            };
            var wfh = new WfhRequest
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id, StartDate = new(2029, 1, 1),
                EndDate = new(2029, 1, 1)
            };
            db.AddRange(revision, exit, leave, wfh);
            await db.SaveChangesAsync();
            revision.BranchId.ShouldBe(DefaultBranchId);
            exit.BranchId.ShouldBe(futureBranch.Id);
            leave.BranchId.ShouldBe(currentBranch.Id);
            wfh.BranchId.ShouldBe(currentBranch.Id);
        });
    }

    [Fact]
    public async Task OnboardingResolver_AllowsInitialFutureAssignmentWithoutChangingWorkResolver()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var date = DateOnly.FromDateTime(App.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime);
            var employee = Employee(DefaultBranchId, joined: date.AddDays(7));
            db.Employees.Add(employee);
            await db.SaveChangesAsync();
            var service = new EmployeeAssignmentService(db, App.Services.GetRequiredService<TimeProvider>());
            (await service.ResolveAsync(DefaultOrganizationId, employee.Id, date)).ShouldBeNull();
            (await service.ResolveForOnboardingAsync(DefaultOrganizationId, employee.Id, date))!.BranchId.ShouldBe(
                DefaultBranchId);
        });
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task ProofDeletion_PreservesOrganizationAndSoftDeleteHistory(bool hard)
    {
        await ExecuteDbContextAsync(async db =>
        {
            var file = new FileEntity
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "proof", ObjectKey = "proof"
            };
            db.Files.Add(file);
            var leave = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, StartDate = new(2025, 1, 1),
                EndDate = new(2025, 1, 1), ProofId = file.Id
            };
            db.LeaveRequests.Add(leave);
            await db.SaveChangesAsync();

            if (hard)
                await db.Database.ExecuteSqlAsync($"DELETE FROM \"Files\" WHERE \"Id\" = {file.Id}");
            else
            {
                db.Files.Remove(file);
                await db.SaveChangesAsync();
            }
            var row = await db.LeaveRequests.AsNoTracking().SingleAsync(l => l.Id == leave.Id);
            row.OrganizationId.ShouldBe(DefaultOrganizationId);
            row.BranchId.ShouldBe(DefaultBranchId);
            row.ProofId.ShouldBe(hard ? null : file.Id);
            await Should.ThrowAsync<PostgresException>(() => db.Database.ExecuteSqlAsync(
                $"UPDATE \"LeaveRequests\" SET \"ProofOrganizationId\" = {Guid.NewGuid()} WHERE \"Id\" = {leave.Id}"));
        });
    }

    [Fact]
    public async Task DirectoryProjection_PreservesRoleScopesAndDeduplicatesNames()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Second", Code = "SEC" };
            var role = new Role { OrganizationId = DefaultOrganizationId, Name = "Scoped", IsScopedAssignable = true };
            db.AddRange(branch, role);
            db.UserRoles.AddRange(
                new UserRole
                {
                    OrganizationId = DefaultOrganizationId, UserId = DefaultUserId, RoleId = role.Id,
                    BranchId = DefaultBranchId
                },
                new UserRole
                {
                    OrganizationId = DefaultOrganizationId, UserId = DefaultUserId, RoleId = role.Id,
                    BranchId = branch.Id
                });
            await db.SaveChangesAsync();
            var response = await db.Employees.Where(e => e.Id == DefaultEmployeeId)
                                   .Select(EmployeeResponseProjection.Selector("")).SingleAsync();
            response.RoleAssignments.Count.ShouldBe(3);
            response.RoleAssignments.Select(g => g.BranchId).ShouldContain(branch.Id);
            response.RoleAssignments.Select(g => g.BranchId).ShouldContain(DefaultBranchId);
            response.RoleAssignments.Select(g => g.BranchId).ShouldContain((Guid?)null);
            response.Roles.Count.ShouldBe(2);
        });
    }

    [Fact]
    public async Task EmployeeBatch_DetectsCycleIntroducedByEarlierAcceptedItem()
    {
        var rows = await ExecuteDbContextAsync(async db =>
        {
            var a = Employee(DefaultBranchId);
            var b = Employee(DefaultBranchId);
            db.Employees.AddRange(a, b);
            await db.SaveChangesAsync();

            return new[]
            {
                (a.Id, Token: ConcurrencyTokenHelper.ToHeader(a.xmin)),
                (b.Id, Token: ConcurrencyTokenHelper.ToHeader(b.xmin))
            };
        });
        var (response, result) = await CreateIdempotentClient()
                                     .PATCHAsync<BatchUpdateSupervisorsEndpoint, BatchUpdateSupervisorsRequest,
                                         BatchOperationResponse>(
                                         new()
                                         {
                                             Items =
                                             [
                                                 new()
                                                 {
                                                     Id = rows[0].Id, IfMatch = rows[0].Token,
                                                     Supervisors = [new(rows[1].Id, SupervisorType.Primary)]
                                                 },
                                                 new()
                                                 {
                                                     Id = rows[1].Id, IfMatch = rows[1].Token,
                                                     Supervisors = [new(rows[0].Id, SupervisorType.Primary)]
                                                 }
                                             ]
                                         });
        response.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        result.Successful.Count.ShouldBe(1);
        result.Failed.Single().Status.ShouldBe(409);
        (await FindEntityAsync<Employee>(rows[0].Id))!.Supervisors.Single().SupervisorId.ShouldBe(rows[1].Id);
        (await FindEntityAsync<Employee>(rows[1].Id))!.Supervisors.ShouldBeEmpty();
    }

    [Fact]
    public async Task DesignationUpdate_DetectsCycleIntroducedByEarlierUpdate()
    {
        var rows = await ExecuteDbContextAsync(async db =>
        {
            var department =
                new Department { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Graph" };
            db.Departments.Add(department);
            var a = new Designation
                { OrganizationId = DefaultOrganizationId, DepartmentId = department.Id, Title = "A" };
            var b = new Designation
                { OrganizationId = DefaultOrganizationId, DepartmentId = department.Id, Title = "B" };
            db.Designations.AddRange(a, b);
            await db.SaveChangesAsync();

            return new[]
            {
                (a.Id, Token: ConcurrencyTokenHelper.ToHeader(a.xmin)),
                (b.Id, Token: ConcurrencyTokenHelper.ToHeader(b.xmin))
            };
        });
        var (first, _) = await CreateIdempotentClient()
                             .PATCHAsync<UpdateDesignationEndpoint, UpdateDesignationRequest, EmptyResponse>(
                                 new()
                                 {
                                     Id = rows[0].Id, IfMatch = rows[0].Token,
                                     ParentDesignationId = rows[1].Id, Title = "A"
                                 });
        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        var (second, _) = await CreateIdempotentClient()
                              .PATCHAsync<UpdateDesignationEndpoint, UpdateDesignationRequest, EmptyResponse>(
                                  new()
                                  {
                                      Id = rows[1].Id, IfMatch = rows[1].Token,
                                      ParentDesignationId = rows[0].Id, Title = "B"
                                  });
        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await FindEntityAsync<Designation>(rows[0].Id))!.ParentDesignationId.ShouldBe(rows[1].Id);
        (await FindEntityAsync<Designation>(rows[1].Id))!.ParentDesignationId.ShouldBeNull();
    }

    [Fact]
    public async Task UserGrantRevision_IsTargetedAndRawSqlInvalidationIsImmediate()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var a = Employee(DefaultBranchId);
            var b = Employee(DefaultBranchId);
            db.Employees.AddRange(a, b);
            var role = new Role
            {
                OrganizationId = DefaultOrganizationId, Name = "Read only", IsScopedAssignable = true,
                Permissions = [new() { PermissionName = AppPermissions.AttendanceRead }]
            };
            db.Roles.Add(role);
            var grant = new UserRole
            {
                OrganizationId = DefaultOrganizationId, UserId = a.User.Id, RoleId = role.Id, BranchId = DefaultBranchId
            };
            db.UserRoles.AddRange(
                grant,
                new UserRole
                {
                    OrganizationId = DefaultOrganizationId, UserId = b.User.Id, RoleId = role.Id,
                    BranchId = DefaultBranchId
                });
            await db.SaveChangesAsync();
            var cache = new Mock<IDistributedCache>();
            cache.Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                 .ThrowsAsync(new IOException("Redis offline"));
            var service = new PermissionCacheService(cache.Object, db);
            (await service.GetUserScopesAsync(DefaultOrganizationId, a.User.Id))[AppPermissions.AttendanceRead]
                .Allows(DefaultBranchId).ShouldBeTrue();
            var before = await db.Users.AsNoTracking().Where(u => u.Id == a.User.Id || u.Id == b.User.Id)
                                 .ToDictionaryAsync(u => u.Id, u => u.AuthorizationRevision);
            await db.Database.ExecuteSqlAsync($"DELETE FROM \"UserRoles\" WHERE \"Id\" = {grant.Id}");
            var after = await db.Users.AsNoTracking().Where(u => u.Id == a.User.Id || u.Id == b.User.Id)
                                .ToDictionaryAsync(u => u.Id, u => u.AuthorizationRevision);
            after[a.User.Id].ShouldBeGreaterThan(before[a.User.Id]);
            after[b.User.Id].ShouldBe(before[b.User.Id]);
            (await db.Organizations.AsNoTracking().SingleAsync(c => c.Id == DefaultOrganizationId))
                .AuthorizationRevision
                .ShouldBe(0);
            (await service.GetUserScopesAsync(DefaultOrganizationId, a.User.Id)).Count.ShouldBe(0);
            cache.Verify(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.AtLeastOnce);
        });
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task FutureHireUpload_RequiresAuthorityOverInitialBranch(bool authorized)
    {
        var employeeId = await ExecuteDbContextAsync(async db =>
        {
            var today = DateOnly.FromDateTime(App.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime);
            var employee = Employee(DefaultBranchId, joined: today.AddDays(7));
            db.Employees.Add(employee);
            await db.SaveChangesAsync();

            return employee.Id;
        });
        App.StorageServiceMock.Setup(s => s.UploadPrivateAsync(
            It.IsAny<string>(),
            It.IsAny<Stream>(),
            It.IsAny<string>(),
            It.IsAny<CancellationToken>())).ReturnsAsync("contract-key");
        var client = CreateIdempotentClient();
        client.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.EmployeesManage);
        client.DefaultRequestHeaders.Add(
            "X-Test-PermissionScopes",
            JsonSerializer.Serialize(
                new[]
                {
                    new PermissionScopeClaim(
                        AppPermissions.EmployeesManage,
                        false,
                        [authorized ? DefaultBranchId : Guid.NewGuid()])
                }));
        using var stream = new MemoryStream(new byte[64]);
        var (response, _) = await client.POSTAsync<UploadFileEndpoint, UploadFileRequest, FileResponse>(
                                new()
                                {
                                    EmployeeId = employeeId, Purpose = FilePurpose.Contract,
                                    File = new FormFile(stream, 0, stream.Length, "File", "contract.pdf")
                                        { Headers = new HeaderDictionary(), ContentType = "application/pdf" }
                                },
                                true);
        response.StatusCode.ShouldBe(authorized ? HttpStatusCode.OK : HttpStatusCode.NotFound);
        App.StorageServiceMock.Verify(
            s => s.UploadPrivateAsync(
                It.IsAny<string>(),
                It.IsAny<Stream>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()),
            authorized ? Times.Once() : Times.Never());
        (await ExecuteDbContextAsync(db => db.Files.CountAsync(f => f.EmployeeId == employeeId))).ShouldBe(
            authorized ? 1 : 0);
    }

    [Fact]
    public async Task PolicyDefaults_AllowOneActiveDefaultAndSoftDeletedHistory()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var first = new AttendancePolicy { OrganizationId = DefaultOrganizationId };
            db.AttendancePolicies.Add(first);
            db.OvertimePolicies.Add(new() { OrganizationId = DefaultOrganizationId });
            await db.SaveChangesAsync();
            db.AttendancePolicies.Remove(first);
            await db.SaveChangesAsync();
            db.AttendancePolicies.Add(new() { OrganizationId = DefaultOrganizationId });
            await db.SaveChangesAsync();
            (await db.AttendancePolicies.CountAsync()).ShouldBe(1);
            (await db.AttendancePolicies.IgnoreQueryFilters(["SoftDelete"]).CountAsync()).ShouldBe(2);
            db.AttendancePolicies.Add(new() { OrganizationId = DefaultOrganizationId });
            var error = await Should.ThrowAsync<DbUpdateException>(() => db.SaveChangesAsync());
            ((PostgresException)error.InnerException!).SqlState.ShouldBe("23505");
        });
    }

    [Fact]
    public async Task PermissionCache_RoleChangesFanOutAndTransactionRollbackCannotPublishUncommittedScopes()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var a = Employee(DefaultBranchId);
            var b = Employee(DefaultBranchId);
            db.Employees.AddRange(a, b);
            var permission = new RolePermission { PermissionName = AppPermissions.AttendanceRead };
            var role = new Role
            {
                OrganizationId = DefaultOrganizationId, Name = "Scoped reader", IsScopedAssignable = true,
                Permissions = [permission]
            };
            db.Roles.Add(role);
            db.UserRoles.AddRange(
                new UserRole
                {
                    OrganizationId = DefaultOrganizationId, RoleId = role.Id, UserId = a.User.Id,
                    BranchId = DefaultBranchId
                },
                new UserRole
                {
                    OrganizationId = DefaultOrganizationId, RoleId = role.Id, UserId = b.User.Id,
                    BranchId = DefaultBranchId
                });
            await db.SaveChangesAsync();
            var cache = new Mock<IDistributedCache>();
            var service = new PermissionCacheService(cache.Object, db);
            var before = await db.Users.AsNoTracking().Where(u => u.Id == a.User.Id || u.Id == b.User.Id)
                                 .ToDictionaryAsync(u => u.Id, u => u.AuthorizationRevision);

            await using (var tx = await db.Database.BeginTransactionAsync())
            {
                await db.Database.ExecuteSqlAsync($"DELETE FROM \"RolePermissions\" WHERE \"Id\" = {permission.Id}");
                (await service.GetUserScopesAsync(DefaultOrganizationId, a.User.Id)).Count.ShouldBe(0);
                cache.Verify(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never());
                cache.Verify(
                    c => c.SetAsync(
                        It.IsAny<string>(),
                        It.IsAny<byte[]>(),
                        It.IsAny<DistributedCacheEntryOptions>(),
                        It.IsAny<CancellationToken>()),
                    Times.Never());
                await tx.RollbackAsync();
            }
            (await service.GetUserScopesAsync(DefaultOrganizationId, a.User.Id)).Count.ShouldBe(1);
            await db.Database.ExecuteSqlAsync($"DELETE FROM \"RolePermissions\" WHERE \"Id\" = {permission.Id}");
            var after = await db.Users.AsNoTracking().Where(u => u.Id == a.User.Id || u.Id == b.User.Id)
                                .ToDictionaryAsync(u => u.Id, u => u.AuthorizationRevision);
            after[a.User.Id].ShouldBeGreaterThan(before[a.User.Id]);
            after[b.User.Id].ShouldBeGreaterThan(before[b.User.Id]);
            (await service.GetUserScopesAsync(DefaultOrganizationId, a.User.Id)).Count.ShouldBe(0);
        });
    }

    [Fact]
    public async Task HierarchyChanges_QueryOnlyAncestorClosurePerSave()
    {
        await ExecuteDbContextAsync(async source =>
        {
            var people = Enumerable.Range(0, 50).Select(_ => Employee(DefaultBranchId)).ToArray();
            source.Employees.AddRange(people);
            await source.SaveChangesAsync();
            var ids = people.Select(e => e.Id).ToArray();
            var options =
                new DbContextOptionsBuilder<AppDbContext>(
                        (DbContextOptions<AppDbContext>)source.GetService<IDbContextOptions>())
                    .AddInterceptors(GraphCommands).Options;
            await using var db = new AppDbContext(options);
            db.CurrentOrganizationId = DefaultOrganizationId;
            var commands = new List<string>();
            GraphCommands.Commands[db.ContextId.InstanceId] = commands;

            try
            {
                await using var tx = await db.Database.BeginTransactionAsync();
                await HierarchyIntegrity.LoadAsync(db, true, CancellationToken.None);
                var employees = await db.Employees.Where(e => ids.Contains(e.Id)).ToListAsync();

                foreach (var employee in employees)
                {
                    employee.Supervisors.Add(
                        new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId });
                    await db.SaveChangesAsync();
                }
                await tx.CommitAsync();
                commands.Count(c => c.Contains("Seyal hierarchy employees")).ShouldBe(0);
                commands.Count(c => c.Contains("WITH RECURSIVE")).ShouldBe(50);
            }
            finally { GraphCommands.Commands.TryRemove(db.ContextId.InstanceId, out _); }
        });
    }

    private sealed class GraphCapture : DbCommandInterceptor
    {
        public ConcurrentDictionary<Guid, List<string>> Commands { get; } = new();

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Context != null &&
                Commands.TryGetValue(eventData.Context.ContextId.InstanceId, out var commands))
                commands.Add(command.CommandText);

            return ValueTask.FromResult(result);
        }
    }
}