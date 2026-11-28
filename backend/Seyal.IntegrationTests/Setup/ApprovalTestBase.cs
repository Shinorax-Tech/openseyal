using System.Net;
using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Moq;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Domain.Services.Approvals;
using Seyal.Features.Approvals;
using Seyal.Features.Attendance.Regularizations;
using Seyal.Features.Attendance.Wfh;
using Seyal.Features.CoreHR.Resignations;
using Seyal.Features.LeaveManagement;
using Seyal.Features.LeaveManagement.Requests;
using Seyal.Features.Payroll.ReimbursementClaims;
using Seyal.Infrastructure.Authentication;
using Shouldly;

namespace Seyal.IntegrationTests.Setup;

public abstract class ApprovalTestBase(SeyalAppFixture app) : SeyalTestBase(app)
{
    protected static readonly DateOnly Today = new(2026, 10, 16);
    protected Guid SecondApproverId { get; } = Guid.NewGuid();
    protected Guid SecondApproverUserId { get; } = Guid.NewGuid();
    protected Guid ComponentId { get; } = Guid.NewGuid();

    protected async Task<DepartmentScopeSeed> SeedDepartmentScopeRequestsAsync()
    {
        var departmentId = Guid.NewGuid();
        var otherDepartmentId = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        var managerUserId = Guid.NewGuid();
        var otherEmployeeId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var ownRequestId = Guid.NewGuid();
        var otherRequestId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            db.Departments.AddRange(
                new Department
                {
                    Id = departmentId,
                    OrganizationId = DefaultOrganizationId,
                    BranchId = DefaultBranchId,
                    Name = "Engineering"
                },
                new Department
                {
                    Id = otherDepartmentId,
                    OrganizationId = DefaultOrganizationId,
                    BranchId = DefaultBranchId,
                    Name = "Finance"
                });
            (await db.EmployeeAssignments.SingleAsync(a => a.EmployeeId == DefaultEmployeeId))
                .DepartmentId = departmentId;
            db.Employees.AddRange(
                new Employee
                {
                    Id = managerId,
                    UserId = managerUserId,
                    OrganizationId = DefaultOrganizationId,
                    JoinedAt = Today.AddYears(-1),
                    User = new()
                    {
                        Id = managerUserId,
                        OrganizationId = DefaultOrganizationId,
                        ClerkId = managerUserId.ToString(),
                        Email = $"{managerUserId:N}@test.com"
                    },
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = Today.AddYears(-1),
                            BranchId = DefaultBranchId
                        }
                    ]
                },
                new Employee
                {
                    Id = otherEmployeeId,
                    UserId = otherUserId,
                    OrganizationId = DefaultOrganizationId,
                    JoinedAt = Today.AddYears(-1),
                    User = new()
                    {
                        Id = otherUserId,
                        OrganizationId = DefaultOrganizationId,
                        ClerkId = otherUserId.ToString(),
                        Email = $"{otherUserId:N}@test.com"
                    },
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = Today.AddYears(-1),
                            BranchId = DefaultBranchId, DepartmentId = otherDepartmentId
                        }
                    ]
                });

            var ownRequest = new LeaveRequest
            {
                Id = ownRequestId,
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                Type = LeaveType.Unpaid,
                StartDate = Today.AddDays(3),
                EndDate = Today.AddDays(3),
                TotalDays = 1
            };
            var otherRequest = new LeaveRequest
            {
                Id = otherRequestId,
                OrganizationId = DefaultOrganizationId,
                EmployeeId = otherEmployeeId,
                Type = LeaveType.Unpaid,
                StartDate = Today.AddDays(3),
                EndDate = Today.AddDays(3),
                TotalDays = 1
            };
            db.LeaveRequests.AddRange(ownRequest, otherRequest);
            await db.SaveChangesAsync();

            await using var transaction = await db.Database.BeginTransactionAsync();
            var engine = new ApprovalExecutionEngine(db);
            await engine.MaterializeAsync(ownRequest, default);
            await engine.MaterializeAsync(otherRequest, default);
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        });

        return new(
            departmentId,
            managerId,
            managerUserId,
            ownRequestId,
            otherRequestId);
    }

    protected HttpClient CreateDepartmentManagerClient(DepartmentScopeSeed seed)
    {
        var permissions = new[]
        {
            AppPermissions.LeavesRead,
            AppPermissions.LeavesApprove,
            AppPermissions.ApprovalsOverride
        };

        return CreateClient(client =>
        {
            client.DefaultRequestHeaders.Add("X-Test-EmployeeId", seed.ManagerId.ToString());
            client.DefaultRequestHeaders.Add("X-Test-UserId", seed.ManagerUserId.ToString());
            client.DefaultRequestHeaders.Add("X-Test-Permissions", string.Join(',', permissions));
            client.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    permissions.Select(permission =>
                        new PermissionScopeClaim(permission, false, [], [seed.DepartmentId]))));
            client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });
    }

    protected override async ValueTask SetupAsync()
    {
        var clock = new Mock<TimeProvider>();
        clock.Setup(c => c.GetUtcNow()).Returns(new DateTimeOffset(2026, 10, 16, 15, 0, 0, TimeSpan.Zero));
        SeyalAppFixture.TimeProviderDictionary[TestExecutionId] = clock.Object;
        await base.SetupAsync();
        await ExecuteDbContextAsync(async db =>
        {
            db.Employees.Add(
                new()
                {
                    Id = SecondApproverId,
                    UserId = SecondApproverUserId,
                    OrganizationId = DefaultOrganizationId,
                    JoinedAt = Today.AddYears(-1),
                    User = new()
                    {
                        Id = SecondApproverUserId,
                        OrganizationId = DefaultOrganizationId,
                        ClerkId = $"second_{SecondApproverUserId:N}",
                        Email = $"second_{SecondApproverUserId:N}@test.com",
                        FirstName = "Second",
                        LastName = "Reviewer"
                    },
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = Today.AddYears(-1),
                            BranchId = DefaultBranchId
                        }
                    ]
                });
            foreach (var rule in await db.ApprovalConfigurations.ToListAsync())
                rule.AdditionalApproverEmployeeIds = [DefaultApproverId, SecondApproverId];

            db.LeaveBalances.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    LeaveType = LeaveType.Casual,
                    Balance = 10
                });
            db.WfhPolicies.Add(new() { OrganizationId = DefaultOrganizationId, AllottedDays = 10 });
            db.AttendancePolicies.Add(
                new() { OrganizationId = DefaultOrganizationId, AllowEmployeeRegularization = true });
            db.ReimbursementComponents.Add(
                new()
                {
                    Id = ComponentId,
                    OrganizationId = DefaultOrganizationId,
                    DisplayName = "Travel",
                    Status = ComponentStatus.Active,
                    MaxLimit = 1000
                });
            await db.SaveChangesAsync();
        });
    }

    protected HttpClient Reviewer(bool second = false, bool permissions = false)
        => CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add(
                "X-Test-UserId",
                (second ? SecondApproverUserId : DefaultApproverUserId).ToString());
            c.DefaultRequestHeaders.Add(
                "X-Test-EmployeeId",
                (second ? SecondApproverId : DefaultApproverId).ToString());
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
            if (!permissions)
                c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        });

    protected async Task<(Guid Id, string Token)> SubmitAsync(ApprovalRequestType type, int requestDayOffset = 3)
    {
        var client = CreateIdempotentClient();

        switch (type)
        {
            case ApprovalRequestType.Leave:
                var leave = await client.POSTAsync<CreateMyRequestEndpoint, CreateMyRequest, MyLeaveRequestResponse>(
                                new()
                                {
                                    StartDate = Today.AddDays(requestDayOffset),
                                    EndDate = Today.AddDays(requestDayOffset),
                                    Type = LeaveType.Casual,
                                    Reason = "Appointment"
                                });
                leave.Response.StatusCode.ShouldBe(
                    HttpStatusCode.Created,
                    await leave.Response.Content.ReadAsStringAsync());

                return (leave.Result.Id, leave.Result.ConcurrencyToken);
            case ApprovalRequestType.Wfh:
                var wfh = await client.POSTAsync<CreateMyWfhRequestEndpoint, CreateWfhRequest, WfhRequestResponse>(
                              new()
                              {
                                  StartDate = Today.AddDays(requestDayOffset),
                                  EndDate = Today.AddDays(requestDayOffset),
                                  Reason = "Remote work"
                              });
                wfh.Response.StatusCode.ShouldBe(
                    HttpStatusCode.Created,
                    await wfh.Response.Content.ReadAsStringAsync());

                return (wfh.Result.Id, wfh.Result.ConcurrencyToken);
            case ApprovalRequestType.AttendanceRegularization:
                var regularization =
                    await client
                        .POSTAsync<CreateMyRegularizationEndpoint, CreateRegularizationRequest, RegularizationResponse>(
                            new()
                            {
                                Date = Today,
                                CheckInTime = new(9, 0),
                                CheckOutTime = new(12, 0),
                                ReasonType = RegularizationReasonType.ForgotToPunch,
                                Reason = "Forgot to punch"
                            });
                regularization.Response.StatusCode.ShouldBe(
                    HttpStatusCode.Created,
                    await regularization.Response.Content.ReadAsStringAsync());

                return (regularization.Result.Id, regularization.Result.ConcurrencyToken);
            case ApprovalRequestType.ReimbursementClaim:
                var claim = await client
                                .POSTAsync<CreateMyReimbursementClaimEndpoint, CreateMyReimbursementClaimRequest,
                                    ReimbursementClaimResponse>(
                                    new()
                                    {
                                        ReimbursementComponentId = ComponentId,
                                        ClaimDate = Today,
                                        ClaimedAmount = 100,
                                        Description = "Travel"
                                    });
                claim.Response.StatusCode.ShouldBe(
                    HttpStatusCode.Created,
                    await claim.Response.Content.ReadAsStringAsync());

                return (claim.Result.Id, claim.Result.ConcurrencyToken);
            default:
                var resignation =
                    await client
                        .POSTAsync<CreateMyResignationEndpoint, CreateMyResignationRequest, ResignationResponse>(
                            new()
                            {
                                RequestedLastWorkingDay = Today.AddDays(30),
                                Reason = "New opportunity"
                            });
                resignation.Response.StatusCode.ShouldBe(
                    HttpStatusCode.Created,
                    await resignation.Response.Content.ReadAsStringAsync());

                return (resignation.Result.Id, resignation.Result.ConcurrencyToken);
        }
    }

    protected async Task<HttpResponseMessage> DecideAsync(ApprovalRequestType type,
                                                          Guid id,
                                                          string token,
                                                          bool second = false,
                                                          bool approve = true,
                                                          decimal amount = 100)
    {
        var result = await Reviewer(second).ReviewAsync<EmptyResponse>(
                         this,
                         type,
                         approve ? ApprovalDecision.Approve : ApprovalDecision.Reject,
                         false,
                         new()
                         {
                             Id = id, IfMatch = $"\"{token}\"", Reason = approve ? null : "Declined",
                             ApprovedAmount = approve && type == ApprovalRequestType.ReimbursementClaim ? amount : null
                         });

        return result.Response;
    }

    protected Task<string> StepTokenAsync(ApprovalRequestType type, Guid id, bool second = false)
        => ExecuteDbContextAsync(db => db.RequestApprovalSteps.AsNoTracking()
                                         .Where(s => s.Round.TargetRequestId == id &&
                                                     s.Round.RequestType == type &&
                                                     s.Round.IsCurrent &&
                                                     s.ApproverEmployeeId ==
                                                     (second ? SecondApproverId : DefaultApproverId))
                                         .Select(s => s.xmin.ToString()).SingleAsync());

    protected async Task<string> TokenAsync(ApprovalRequestType type, Guid id)
        => type switch
        {
            ApprovalRequestType.Leave => await GetConcurrencyTokenAsync<LeaveRequest>(id),
            ApprovalRequestType.Wfh => await GetConcurrencyTokenAsync<WfhRequest>(id),
            ApprovalRequestType.AttendanceRegularization =>
                await GetConcurrencyTokenAsync<AttendanceRegularizationRequest>(id),
            ApprovalRequestType.ReimbursementClaim => await GetConcurrencyTokenAsync<ReimbursementClaim>(id),
            _ => await GetConcurrencyTokenAsync<ResignationRequest>(id)
        };

    protected sealed record DepartmentScopeSeed(Guid DepartmentId,
                                                Guid ManagerId,
                                                Guid ManagerUserId,
                                                Guid OwnRequestId,
                                                Guid OtherRequestId);
}