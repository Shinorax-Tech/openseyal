using System.Net;
using System.Security.Claims;
using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Npgsql;
using Seyal.Data;
using Seyal.Domain.Common;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Domain.Services.Payroll;
using Seyal.Features.Approvals;
using Seyal.Features.Attendance.Timesheets;
using Seyal.Features.Attendance.Wfh;
using Seyal.Features.CoreHR.Employees;
using Seyal.Features.LeaveManagement.Requests;
using Seyal.Features.Payroll.Salaries;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.BranchScoping;

public class BranchScopingTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private static readonly DateOnly Start = new(2020, 1, 1);
    private static readonly DateOnly Transfer = new(2020, 1, 16);

    private async Task<(Guid Employee, Guid Branch)> SeedAsync()
    {
        return await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Paris", Code = "PAR" };
            var user = new User
            {
                ClerkId = Guid.NewGuid().ToString(), Email = $"{Guid.NewGuid()}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            var employee = new Employee
            {
                OrganizationId = DefaultOrganizationId,
                User = user,
                UserId = user.Id,
                JoinedAt = Start,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = Start, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Branches.Add(branch);
            db.Employees.Add(employee);
            await db.SaveChangesAsync();
            employee.Assignments.Single().EffectiveTo = Transfer;
            db.EmployeeAssignments.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id, BranchId = branch.Id,
                    EffectiveFrom = Transfer
                });
            await db.SaveChangesAsync();

            return (employee.Id, branch.Id);
        });
    }

    private HttpClient Reader(Guid branch)
        => CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.AttendanceRead);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[]
                    {
                        new PermissionScopeClaim(AppPermissions.AttendanceRead, false, [branch])
                    }));
        });

    [Fact]
    public async Task Transfer_PreservesHistoricalOwnershipAndDetailScope()
    {
        var (employee, branch) = await SeedAsync();
        var ids = await ExecuteDbContextAsync(async db =>
        {
            var old =
                new TimeSheet
                    { OrganizationId = DefaultOrganizationId, EmployeeId = employee, Date = Transfer.AddDays(-1) };
            var recent = new TimeSheet
                { OrganizationId = DefaultOrganizationId, EmployeeId = employee, Date = Transfer };
            db.TimeSheets.AddRange(old, recent);
            await db.SaveChangesAsync();
            old.BranchId.ShouldBe(DefaultBranchId);
            recent.BranchId.ShouldBe(branch);

            return (old.Id, recent.Id);
        });
        var (oldResponse, oldDto) = await Reader(DefaultBranchId)
                                        .GETAsync<GetTimesheetEndpoint, GetTimesheetRequest, TimeSheetResponse>(
                                            new() { Id = ids.Item1 });
        oldResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        oldDto.BranchId.ShouldBe(DefaultBranchId);
        var (hidden, _) = await Reader(branch)
                              .GETAsync<GetTimesheetEndpoint, GetTimesheetRequest, EmptyResponse>(
                                  new() { Id = ids.Item1 });
        hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var (newResponse, _) = await Reader(branch)
                                   .GETAsync<GetTimesheetEndpoint, GetTimesheetRequest, TimeSheetResponse>(
                                       new() { Id = ids.Item2 });
        newResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SupervisorAccess_IsExplicitAndDoesNotGrantPayroll()
    {
        var (employee, branch) = await SeedAsync();
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Employees.SingleAsync(e => e.Id == employee)).Supervisors.Add(
                new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId });
            var timesheet = new TimeSheet
                { OrganizationId = DefaultOrganizationId, EmployeeId = employee, Date = Transfer };
            db.TimeSheets.Add(timesheet);
            await db.SaveChangesAsync();
            var actor = new Mock<ICurrentUserService> { CallBase = true };
            actor.SetupGet(u => u.EmployeeId).Returns(DefaultEmployeeId);
            actor.Setup(u => u.GetScope(It.IsAny<string>())).Returns(UserPermissionScope.None);
            (await db.TimeSheets.AuthorizeScope(actor.Object, AppPermissions.AttendanceRead, includeDirectReports: true)
                     .CountAsync())
                .ShouldBe(1);
            (await db.TimeSheets.AuthorizeScope(actor.Object, AppPermissions.PayrollRead).CountAsync()).ShouldBe(0);
            (await db.TimeSheets.AuthorizeScope(actor.Object, AppPermissions.AttendanceRead, true).CountAsync())
                .ShouldBe(0);
        });
    }

    [Fact]
    public async Task Database_RejectsOverlappingAssignments()
    {
        var (employee, branch) = await SeedAsync();
        await ExecuteDbContextAsync(async db =>
        {
            db.EmployeeAssignments.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = employee, BranchId = branch,
                    EffectiveFrom = Transfer.AddDays(1)
                });
            await Should.ThrowAsync<PostgresException>(() => db.SaveChangesAsync());
        });
    }

    [Fact]
    public async Task Database_RejectsRawOwnershipRewrite()
    {
        var (employee, branch) = await SeedAsync();
        await ExecuteDbContextAsync(async db =>
        {
            var record = new TimeSheet { OrganizationId = DefaultOrganizationId, EmployeeId = employee, Date = Start };
            db.TimeSheets.Add(record);
            await db.SaveChangesAsync();
            await Should.ThrowAsync<PostgresException>(()
                => db.Database.ExecuteSqlAsync(
                    $"UPDATE \"TimeSheets\" SET \"BranchId\" = {branch} WHERE \"Id\" = {record.Id}"));
        });
    }

    [Fact]
    public async Task Payroll_AllocatesEveryCentAcrossEffectiveSegments()
    {
        var (employeeId, branch) = await SeedAsync();
        await ExecuteDbContextAsync(async db =>
        {
            var employee = await db.Employees.SingleAsync(e => e.Id == employeeId);
            var slip = new PaySlip
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = employeeId, PayPeriodStart = Start,
                PayPeriodEnd = new(2020, 1, 31),
                LineItems = [new() { OrganizationId = DefaultOrganizationId, Amount = 100.01m }]
            };
            var allocations = await new PayslipAllocationService(db).CalculateAsync(slip, employee, default);
            slip.BranchId.ShouldBe(branch);
            allocations.Count.ShouldBe(2);
            allocations.Sum(a => a.Amount).ShouldBe(100.01m);
            allocations.Single(a => a.BranchId == DefaultBranchId).Amount.ShouldBe(48.39m);
            allocations.Single(a => a.BranchId == branch).Amount.ShouldBe(51.62m);
        });
    }

    [Fact]
    public async Task TransactionWithoutAssignment_IsRejected()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.TimeSheets.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = new(1900, 1, 1)
                });
            var error = await Should.ThrowAsync<ApiException>(() => db.SaveChangesAsync());
            error.StatusCode.ShouldBe(409);
        });
    }

    [Fact]
    public void PermissionScopes_DoNotMixDifferentPermissionBranches()
    {
        var other = Guid.NewGuid();
        var principal = new ClaimsPrincipal(
            new ClaimsIdentity(
                new[]
                {
                    new Claim(
                        PermissionScopes.ClaimType,
                        JsonSerializer.Serialize(
                            new PermissionScopeClaim(AppPermissions.AttendanceRead, false, [DefaultBranchId]))),
                    new Claim(
                        PermissionScopes.ClaimType,
                        JsonSerializer.Serialize(new PermissionScopeClaim(AppPermissions.PayrollRead, false, [other])))
                },
                "test"));
        PermissionScopes.Read(principal, AppPermissions.AttendanceRead).Allows(other).ShouldBeFalse();
        PermissionScopes.Read(principal, AppPermissions.PayrollRead).Allows(DefaultBranchId).ShouldBeFalse();
        PermissionScopes.Read(principal, AppPermissions.EmployeesManage).ShouldBe(UserPermissionScope.None);
    }

    [Fact]
    public void BranchAdministrator_CannotWriteOrganizationDefaults()
    {
        var actor = new Mock<ICurrentUserService> { CallBase = true };
        actor.Setup(u => u.GetScope(AppPermissions.AttendanceManage))
             .Returns(new UserPermissionScope(false, new HashSet<Guid> { DefaultBranchId }));
        actor.Object.EnsureScope(AppPermissions.AttendanceManage, DefaultBranchId);
        Should.Throw<ApiException>(() => actor.Object.EnsureScope(
            AppPermissions.AttendanceManage,
            null)).StatusCode.ShouldBe(403);
    }

    [Fact]
    public async Task ScheduledTransfer_CanBeCancelledWithEmployeeConcurrency()
    {
        var (_, branch) = await SeedAsync();
        var token = await ExecuteDbContextAsync(async db
                        => (await db.Employees.SingleAsync(e => e.Id == DefaultEmployeeId)).xmin.ToString());
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);
        var (created, employee) = await CreateIdempotentClient(token)
                                      .POSTAsync<CreateEmployeeTransferEndpoint, EmployeeTransferRequest,
                                          EmployeeResponse>(
                                          new()
                                          {
                                              Id = DefaultEmployeeId, BranchId = branch, EffectiveFrom = tomorrow
                                          });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        employee.BranchId.ShouldBe(DefaultBranchId);
        var transfer = await ExecuteDbContextAsync(async db
                           => await db.EmployeeAssignments.SingleAsync(a
                                  => a.EmployeeId == DefaultEmployeeId && a.EffectiveFrom == tomorrow));
        var (cancelled, restored) = await CreateIdempotentClient(employee.ConcurrencyToken)
                                        .DELETEAsync<CancelEmployeeTransferEndpoint, CancelEmployeeTransferRequest,
                                            EmployeeResponse>(
                                            new()
                                            {
                                                Id = DefaultEmployeeId, TransferId = transfer.Id
                                            });
        cancelled.StatusCode.ShouldBe(HttpStatusCode.OK);
        restored.BranchId.ShouldBe(DefaultBranchId);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.EmployeeAssignments.SingleAsync(a => a.Id == transfer.Id)).CancelledAt.ShouldNotBeNull();
            (await db.EmployeeAssignments.SingleAsync(a => a.EmployeeId == DefaultEmployeeId && a.CancelledAt == null))
                .EffectiveTo.ShouldBeNull();
        });
    }

    [Fact]
    public async Task Transfer_RequiresAuthorityInBothBranches()
    {
        var (_, branch) = await SeedAsync();
        var token = await ExecuteDbContextAsync(async db
                        => (await db.Employees.SingleAsync(e => e.Id == DefaultEmployeeId)).xmin.ToString());
        var client = CreateIdempotentClient(token);
        client.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.EmployeesManage);
        client.DefaultRequestHeaders.Add(
            "X-Test-PermissionScopes",
            JsonSerializer.Serialize(
                new[] { new PermissionScopeClaim(AppPermissions.EmployeesManage, false, [DefaultBranchId]) }));
        var (response, _) =
            await client.POSTAsync<CreateEmployeeTransferEndpoint, EmployeeTransferRequest, EmptyResponse>(
                new()
                {
                    Id = DefaultEmployeeId, BranchId = branch,
                    EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1)
                });
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PermissionCache_RevisionMakesGrantChangesImmediatelyVisible()
    {
        var (employee, branch) = await SeedAsync();
        using var scope = App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CurrentOrganizationId = DefaultOrganizationId;
        var cache = scope.ServiceProvider.GetRequiredService<IPermissionCacheService>();
        var userId = await db.Employees.Where(e => e.Id == employee).Select(e => e.UserId).SingleAsync();
        (await cache.GetUserScopesAsync(DefaultOrganizationId, userId)).Count.ShouldBe(0);
        var role = new Role
        {
            OrganizationId = DefaultOrganizationId, Name = "Scoped attendance", IsScopedAssignable = true,
            Permissions = [new() { PermissionName = AppPermissions.AttendanceRead }]
        };
        db.Roles.Add(role);
        db.UserRoles.Add(
            new()
            {
                OrganizationId = DefaultOrganizationId, UserId = userId, Role = role, RoleId = role.Id,
                BranchId = branch
            });
        await db.SaveChangesAsync();
        var scopes = await cache.GetUserScopesAsync(DefaultOrganizationId, userId);
        scopes[AppPermissions.AttendanceRead].Allows(branch).ShouldBeTrue();
        scopes[AppPermissions.AttendanceRead].Allows(DefaultBranchId).ShouldBeFalse();
        db.UserRoles.Remove(await db.UserRoles.SingleAsync(g => g.UserId == userId));
        await db.SaveChangesAsync();
        (await cache.GetUserScopesAsync(DefaultOrganizationId, userId)).Count.ShouldBe(0);
    }

    [Fact]
    public async Task LeaveApproval_SupervisorCanApproveAcrossBranches()
    {
        var (employeeId, _) = await SeedAsync();
        var request = await ExecuteDbContextAsync(async db =>
        {
            (await db.Employees.SingleAsync(e => e.Id == employeeId)).Supervisors.Add(
                new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId });
            var leave = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = employeeId,
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1),
                Type = LeaveType.Unpaid, TotalDays = 1, Status = RequestStatus.Pending
            };
            db.LeaveRequests.Add(leave);
            await db.SaveChangesAsync();

            return leave;
        });
        var stepToken = await ExecuteDbContextAsync(db => db.RequestApprovalSteps.AsNoTracking()
                                                            .Where(s => s.Round.TargetRequestId == request.Id &&
                                                                        s.Round.IsCurrent &&
                                                                        s.ApproverEmployeeId == DefaultEmployeeId)
                                                            .Select(s => s.xmin.ToString()).SingleAsync());
        var client = CreateIdempotentClient(stepToken);
        client.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        var (response, _) =
            await client.ReviewAsync<EmptyResponse>(
                this,
                ApprovalRequestType.Leave,
                ApprovalDecision.Approve,
                false,
                new() { Id = request.Id });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task LeaveApproval_GlobalAdministratorCanApproveOwnRequest()
    {
        _ = await CreateApproverClientAsync();
        var request = await ExecuteDbContextAsync(async db =>
        {
            var leave = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1),
                Type = LeaveType.Unpaid, TotalDays = 1, Status = RequestStatus.Pending
            };
            db.LeaveRequests.Add(leave);
            await db.SaveChangesAsync();

            return leave;
        });
        var (response, _) = await CreateIdempotentClient(request.xmin.ToString())
                                .ReviewAsync<EmptyResponse>(
                                    this,
                                    ApprovalRequestType.Leave,
                                    ApprovalDecision.Approve,
                                    true,
                                    new() { Id = request.Id, Approve = true, Reason = "Administrative self-review" });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task LeavePreview_UsesEachDatesEffectiveBranchHoliday()
    {
        var (employee, branch) = await SeedAsync();
        await ExecuteDbContextAsync(async db =>
        {
            db.PublicHolidays.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = branch,
                    Date = Transfer, Name = "Paris holiday", Type = PublicHolidayType.Mandatory
                });
            await db.SaveChangesAsync();
        });
        var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-EmployeeId", employee.ToString()));
        var (response, result) = await client
                                     .GETAsync<CalculateLeaveCostEndpoint, CalculateLeaveCostRequest,
                                         CalculateLeaveCostResponse>(
                                         new()
                                         {
                                             StartDate = Transfer.AddDays(-1), EndDate = Transfer,
                                             Type = LeaveType.Unpaid
                                         });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.TotalDeductibleDays.ShouldBe(1m);
        result.Days.Select(d => (d.Date, d.Cost, d.Reason)).ShouldBe(
            new[]
            {
                (Transfer.AddDays(-1), 1m, "WorkingDay"),
                (Transfer, 0m, "Holiday: Paris holiday")
            });
    }

    [Fact]
    public async Task WfhSubmission_RequiresApprovalIfAnyEffectiveBranchRequiresIt()
    {
        _ = await CreateApproverClientAsync();
        var (_, branch) = await SeedAsync();
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(7);
        while (date.DayOfWeek != DayOfWeek.Monday)
            date = date.AddDays(1);
        await ExecuteDbContextAsync(async db =>
        {
            var current = await db.EmployeeAssignments.SingleAsync(a => a.EmployeeId == DefaultEmployeeId);
            current.EffectiveTo = date.AddDays(1);
            db.EmployeeAssignments.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId, BranchId = branch, EffectiveFrom = date.AddDays(1)
                });
            db.WfhPolicies.AddRange(
                new WfhPolicy
                {
                    OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId,
                    AllottedDays = 20, RequireManagerApproval = false
                },
                new WfhPolicy
                {
                    OrganizationId = DefaultOrganizationId, BranchId = branch,
                    AllottedDays = 20, RequireManagerApproval = true
                });
            await db.SaveChangesAsync();
        });
        var (response, request) = await CreateIdempotentClient()
                                      .POSTAsync<CreateMyWfhRequestEndpoint, CreateWfhRequest, WfhRequestResponse>(
                                          new()
                                          {
                                              StartDate = date, EndDate = date.AddDays(1),
                                              Reason = "Across scheduled transfer"
                                          });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        request.Status.ShouldBe(RequestStatus.Pending);
        await ExecuteDbContextAsync(async db =>
        {
            var allocations = await db.RequestDayAllocations.Where(a => a.WfhRequestId == request.Id)
                                      .OrderBy(a => a.Date).ToListAsync();
            allocations.Count.ShouldBe(2);
            allocations[0].BranchId.ShouldBe(DefaultBranchId);
            allocations[1].BranchId.ShouldBe(branch);
        });
    }

    [Fact]
    public async Task SalaryDetail_SelfAccessIsIndependentOfAdministrativeBranches()
    {
        var (_, branch) = await SeedAsync();
        var salary = await ExecuteDbContextAsync(async db =>
        {
            var record = new Salary
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow), AnnualCtc = 120000
            };
            db.Salaries.Add(record);
            await db.SaveChangesAsync();

            return record;
        });
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.PayrollRead);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[]
                        { new PermissionScopeClaim(AppPermissions.PayrollRead, false, [branch]) }));
        });
        var (response, result) =
            await client.GETAsync<GetSalaryEndpoint, GetSalaryRequest, SalaryResponse>(new() { Id = salary.Id });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.EmployeeId.ShouldBe(DefaultEmployeeId);
        result.BranchId.ShouldBe(DefaultBranchId);
    }

    [Fact]
    public async Task Claim_UsesExpenseDateBranchAndRejectsRawDateRewrite()
    {
        var (employee, _) = await SeedAsync();
        await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
                { OrganizationId = DefaultOrganizationId, DisplayName = "Travel" };
            var claim = new ReimbursementClaim
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = employee,
                ReimbursementComponent = component, ClaimDate = Transfer.AddDays(-1), ClaimedAmount = 100
            };
            db.ReimbursementClaims.Add(claim);
            await db.SaveChangesAsync();
            claim.BranchId.ShouldBe(DefaultBranchId);
            await Should.ThrowAsync<PostgresException>(() => db.Database.ExecuteSqlAsync(
                $"UPDATE \"ReimbursementClaims\" SET \"ClaimDate\" = {Transfer} WHERE \"Id\" = {claim.Id}"));
        });
    }
}