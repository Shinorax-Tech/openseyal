using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using System.Security.Claims;
using System.Text.Json;
using FastEndpoints;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Seyal.Data;
using Seyal.Domain.Common;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.Employees;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.BranchScoping;

public class BranchScopingReviewTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private static readonly LockCapture Capture = new();

    [Fact]
    public async Task OwnershipPreparation_LocksBatchEmployeesOnceInDatabaseOrder()
    {
        await ExecuteDbContextAsync(async source =>
        {
            var otherUser = new User
            {
                OrganizationId = DefaultOrganizationId, ClerkId = Guid.NewGuid().ToString(),
                Email = $"{Guid.NewGuid()}@test.com"
            };
            var otherEmployee = new Employee
            {
                OrganizationId = DefaultOrganizationId,
                User = otherUser,
                JoinedAt = new(2020, 1, 1),
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = new(2020, 1, 1),
                        BranchId = DefaultBranchId
                    }
                ]
            };
            source.Employees.Add(otherEmployee);
            await source.SaveChangesAsync();
            var options =
                new DbContextOptionsBuilder<AppDbContext>(
                        (DbContextOptions<AppDbContext>)source.GetService<IDbContextOptions>())
                    .AddInterceptors(Capture).Options;
            await using var db = new AppDbContext(
                options,
                timeProvider: App.Services.GetRequiredService<TimeProvider>());
            db.CurrentOrganizationId = DefaultOrganizationId;
            var commands = new List<string>();
            Capture.Commands[db.ContextId.InstanceId] = commands;

            try
            {
                var date = new DateOnly(2025, 1, 1);
                db.AttendanceSessions.AddRange(
                    Enumerable.Range(0, 50).Select(i => new AttendanceSession
                    {
                        OrganizationId = DefaultOrganizationId,
                        EmployeeId = i % 2 == 0 ? DefaultEmployeeId : otherEmployee.Id,
                        Date = date,
                        CheckIn = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddMinutes(i * 2),
                        CheckOut = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddMinutes(i * 2 + 1)
                    }));
                await db.SaveChangesAsync();
                var locks = commands.Where(c => c.Contains("FROM \"Employees\"") && c.Contains("FOR UPDATE")).ToArray();
                locks.Length.ShouldBe(1);
                locks[0].ShouldContain("ORDER BY \"Id\" FOR UPDATE");
                locks[0].ShouldContain("ANY(");
                (await db.AttendanceSessions.CountAsync()).ShouldBe(50);
                db.AttendanceSessions.Local.ShouldAllBe(s => s.BranchId == DefaultBranchId && s.BranchName.Length > 0);
            }
            finally { Capture.Commands.TryRemove(db.ContextId.InstanceId, out _); }
        });
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task LeaveSelfApproval_RequiresGlobalAuthority(bool global)
    {
        _ = await CreateApproverClientAsync();
        var seeded = await ExecuteDbContextAsync(async db =>
        {
            var date = DateOnly.FromDateTime(App.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime)
                               .AddDays(1);
            var request = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                StartDate = date, EndDate = date, TotalDays = 1m, Type = LeaveType.Sick, Status = RequestStatus.Pending
            };
            db.LeaveRequests.Add(request);
            db.LeaveBalances.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, LeaveType = LeaveType.Sick,
                    Balance = 10m
                });
            await db.SaveChangesAsync();

            return (request.Id, Token: ConcurrencyTokenHelper.ToHeader(request.xmin));
        });
        var client = CreateIdempotentClient(seeded.Token);
        client.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.LeavesApprove);
        client.DefaultRequestHeaders.Add(
            "X-Test-PermissionScopes",
            JsonSerializer.Serialize(
                new[]
                {
                    new PermissionScopeClaim(AppPermissions.LeavesApprove, global, [DefaultBranchId])
                }));

        var (response, _) =
            await client.ReviewAsync<EmptyResponse>(
                this,
                ApprovalRequestType.Leave,
                ApprovalDecision.Approve,
                false,
                new() { Id = seeded.Id, IfMatch = seeded.Token });
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.LeaveRequests.AsNoTracking().SingleAsync(r => r.Id == seeded.Id)).Status.ShouldBe(
                RequestStatus.Pending);
            (await db.LeaveBalances.AsNoTracking().SingleAsync(r => r.EmployeeId == DefaultEmployeeId)).Balance
                .ShouldBe(10m);
            (await db.LeaveTransactions.CountAsync(r => r.EmployeeId == DefaultEmployeeId)).ShouldBe(0);
        });
    }

    [Fact]
    public void PermissionScopes_CacheUnionAndRefreshForReplacementPrincipal()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var identity = new ClaimsIdentity(
            new[]
            {
                new Claim(
                    PermissionScopes.ClaimType,
                    JsonSerializer.Serialize(new PermissionScopeClaim("read", false, [first, Guid.Empty]))),
                new Claim(
                    PermissionScopes.ClaimType,
                    JsonSerializer.Serialize(new PermissionScopeClaim("read", false, [second]))),
                new Claim(PermissionScopes.ClaimType, "invalid json"),
                new Claim(
                    PermissionScopes.ClaimType,
                    JsonSerializer.Serialize(new PermissionScopeClaim("write", true, [])))
            },
            "test");
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new(identity) } };
        var service = new CurrentUserService(accessor, TimeProvider.System);
        var scope = service.GetScope("read");
        scope.IsGlobal.ShouldBeFalse();
        scope.AllowedBranchIds.Order().ShouldBe(new[] { first, second }.Order());
        ReferenceEquals(scope, service.GetScope("read")).ShouldBeTrue();
        service.GetScope("write").IsGlobal.ShouldBeTrue();
        service.GetScope("missing").ShouldBe(UserPermissionScope.None);
        accessor.HttpContext.User = new(new ClaimsIdentity());
        service.GetScope("read").ShouldBe(UserPermissionScope.None);
    }

    [Fact]
    public async Task FutureHire_DisplaysInitialOrganizationButRejectsEarlierTransactions()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var today = DateOnly.FromDateTime(App.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime);
            var start = today.AddYears(1);
            var user = new User
            {
                OrganizationId = DefaultOrganizationId, ClerkId = Guid.NewGuid().ToString(),
                Email = $"{Guid.NewGuid()}@test.com"
            };
            var employee = new Employee
            {
                OrganizationId = DefaultOrganizationId,
                Organization = await db.Organizations.SingleAsync(c => c.Id == DefaultOrganizationId),
                User = user,
                JoinedAt = start,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = start, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(employee);
            await db.SaveChangesAsync();
            employee.BranchId.ShouldBe(DefaultBranchId);
            employee.AssignmentDateOverride = today;
            employee.BranchId.ShouldBeNull();
            employee.AssignmentDateOverride = null;
            var projected = await db.Employees.Where(e => e.Id == employee.Id).Select(e => e.BranchId).SingleAsync();
            projected.ShouldBe(DefaultBranchId);
            var actor = new Mock<ICurrentUserService> { CallBase = true };
            actor.SetupGet(u => u.ScopeDate).Returns(today);
            actor.Setup(u => u.GetScope(AppPermissions.EmployeesRead)).Returns(
                new UserPermissionScope(false, new HashSet<Guid> { DefaultBranchId }));
            (await db.Employees.AuthorizeScope(actor.Object, AppPermissions.EmployeesRead)
                     .CountAsync(e => e.Id == employee.Id)).ShouldBe(1);
            db.TimeSheets.Add(new() { OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id, Date = today });
            (await Should.ThrowAsync<ApiException>(() => db.SaveChangesAsync())).StatusCode.ShouldBe(409);
        });
    }

    [Fact]
    public async Task EmployeeQueries_LoadAssignmentsOnlyWhenExplicitlyRequested()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var bare = db.Employees.AsNoTracking().Where(e => e.Id == DefaultEmployeeId);
            bare.ToQueryString().ShouldNotContain("JOIN \"EmployeeAssignments\"");
            (await bare.SingleAsync()).Assignments.Count.ShouldBe(0);
            var detailed = await bare.Include(e => e.Branch).SingleAsync();
            detailed.Assignments.Count.ShouldBe(1);
            detailed.BranchId.ShouldBe(DefaultBranchId);
            detailed.Branch.ShouldNotBeNull();
            detailed.Branch.Name.ShouldNotBeNullOrWhiteSpace();
        });
    }

    [Fact]
    public async Task DelegatedReplacement_RoundTripsProtectedGrantsButCannotRestoreThem()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                OrganizationId = DefaultOrganizationId, ClerkId = Guid.NewGuid().ToString(),
                Email = $"{Guid.NewGuid()}@test.com"
            };
            var employee = new Employee
            {
                OrganizationId = DefaultOrganizationId,
                User = user,
                JoinedAt = new(2020, 1, 1),
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = new(2020, 1, 1),
                        BranchId = DefaultBranchId
                    }
                ]
            };
            var branch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Protected", Code = "PRT" };
            var role =
                new Role { OrganizationId = DefaultOrganizationId, Name = "Delegate", IsScopedAssignable = true };
            db.Employees.Add(employee);
            db.Branches.Add(branch);
            db.Roles.Add(role);
            await db.SaveChangesAsync();
            var protectedGrant = new UserRole
                { OrganizationId = DefaultOrganizationId, UserId = user.Id, RoleId = role.Id, BranchId = branch.Id };
            db.UserRoles.Add(protectedGrant);
            await db.SaveChangesAsync();
            var actor = new Mock<ICurrentUserService> { CallBase = true };
            actor.SetupGet(u => u.OrganizationId).Returns(DefaultOrganizationId);
            actor.SetupGet(u => u.UserId).Returns(DefaultUserId);
            actor.SetupGet(u => u.ScopeDate).Returns(
                DateOnly.FromDateTime(App.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime));
            actor.Setup(u => u.GetScope(It.IsAny<string>())).Returns(UserPermissionScope.None);
            actor.Setup(u => u.GetScope(AppPermissions.RoleAssignmentsManage)).Returns(
                new UserPermissionScope(false, new HashSet<Guid> { DefaultBranchId }));
            actor.Setup(u => u.CanAccessBranch(DefaultBranchId, AppPermissions.RoleAssignmentsManage)).Returns(true);
            var service = new RoleAssignmentService(db, actor.Object);
            await service.ReplaceAsync(
                employee.Id,
                ConcurrencyTokenHelper.ToHeader(employee.xmin),
                [new(role.Id, branch.Id), new(role.Id, DefaultBranchId)],
                CancellationToken.None);
            var grants = await db.UserRoles.AsNoTracking().Where(g => g.UserId == user.Id).ToListAsync();
            grants.Count.ShouldBe(2);
            grants.Single(g => g.BranchId == branch.Id).Id.ShouldBe(protectedGrant.Id);
            db.UserRoles.Remove(protectedGrant);
            await db.SaveChangesAsync();
            var error = await Should.ThrowAsync<ApiException>(() => service.ReplaceAsync(
                            employee.Id,
                            ConcurrencyTokenHelper.ToHeader(employee.xmin),
                            [new(role.Id, branch.Id)],
                            CancellationToken.None));
            error.StatusCode.ShouldBe(403);
        });
    }

    private sealed class LockCapture : DbCommandInterceptor
    {
        public ConcurrentDictionary<Guid, List<string>> Commands { get; } = new();

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Context != null &&
                Commands.TryGetValue(eventData.Context.ContextId.InstanceId, out var commands))
                commands.Add(command.CommandText);

            return ValueTask.FromResult(result);
        }
    }
}