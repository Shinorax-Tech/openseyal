using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.LeaveManagement;
using Seyal.Features.LeaveManagement.Requests;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Requests;

public class GetRequestTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetRequest_WithGlobalPermission_ReturnsOk()
    {
        var leaveRequestId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var leaveRequest = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(6)),
                TotalDays = 2m,
                Type = LeaveType.Sick,
                Status = RequestStatus.Pending,
                Reason = "Doctor Appointment"
            };
            db.LeaveRequests.Add(leaveRequest);
            await db.SaveChangesAsync();

            leaveRequestId = leaveRequest.Id;
        });

        var client = CreateClient();
        var req = new GetRequestRequest { Id = leaveRequestId };

        var (rsp, res) =
            await client.GETAsync<GetRequestEndpoint, GetRequestRequest, EmployeeLeaveRequestResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(leaveRequestId);
        res.EmployeeId.ShouldBe(DefaultEmployeeId);
        res.Reason.ShouldBe("Doctor Appointment");
        res.Type.ShouldBe(LeaveType.Sick);
        res.Status.ShouldBe(RequestStatus.Pending);
    }

    [Fact]
    public async Task GetRequest_AsSupervisorWithoutGlobalPermission_ReturnsOk()
    {
        var subEmpId = Guid.Empty;
        var leaveRequestId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var subUserId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = subUserId,
                    ClerkId = $"c_{subUserId:N}",
                    Email = $"sub_{subUserId:N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });

            var subEmp = new Employee
            {
                UserId = subUserId,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                Supervisors = [new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId }],
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(subEmp);

            var leaveRequest = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = subEmp.Id,
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10)),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(11)),
                TotalDays = 2m,
                Type = LeaveType.Casual,
                Status = RequestStatus.Pending,
                Reason = "Subordinate Leave"
            };
            db.LeaveRequests.Add(leaveRequest);
            await db.SaveChangesAsync();

            subEmpId = subEmp.Id;
            leaveRequestId = leaveRequest.Id;
        });

        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); });
        var req = new GetRequestRequest { Id = leaveRequestId };

        var (rsp, res) =
            await client.GETAsync<GetRequestEndpoint, GetRequestRequest, EmployeeLeaveRequestResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(leaveRequestId);
        res.EmployeeId.ShouldBe(subEmpId);
        res.Reason.ShouldBe("Subordinate Leave");
    }

    [Fact]
    public async Task GetRequest_AsSelfWithoutGlobalPermission_ReturnsOk()
    {
        var leaveRequestId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var leaveRequest = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3)),
                TotalDays = 2m,
                Type = LeaveType.Earned,
                Status = RequestStatus.Approved,
                Reason = "Personal time"
            };
            db.LeaveRequests.Add(leaveRequest);
            await db.SaveChangesAsync();

            leaveRequestId = leaveRequest.Id;
        });

        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); });
        var req = new GetRequestRequest { Id = leaveRequestId };

        var (rsp, res) =
            await client.GETAsync<GetRequestEndpoint, GetRequestRequest, EmployeeLeaveRequestResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(leaveRequestId);
        res.EmployeeId.ShouldBe(DefaultEmployeeId);
    }

    [Fact]
    public async Task GetRequest_UnrelatedEmployeeWithoutGlobalPermission_ReturnsNotFound()
    {
        var leaveRequestId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var otherUserId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = otherUserId,
                    ClerkId = $"c_{otherUserId:N}",
                    Email = $"other_{otherUserId:N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });

            var otherEmp = new Employee
            {
                UserId = otherUserId,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(otherEmp);

            var leaveRequest = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = otherEmp.Id,
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(15)),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(16)),
                TotalDays = 2m,
                Type = LeaveType.Casual,
                Status = RequestStatus.Pending,
                Reason = "Unrelated Leave"
            };
            db.LeaveRequests.Add(leaveRequest);
            await db.SaveChangesAsync();

            leaveRequestId = leaveRequest.Id;
        });

        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); });
        var req = new GetRequestRequest { Id = leaveRequestId };

        var (rsp, _) = await client.GETAsync<GetRequestEndpoint, GetRequestRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetRequest_NonExistentId_ReturnsNotFound()
    {
        var client = CreateClient();
        var req = new GetRequestRequest { Id = Guid.NewGuid() };

        var (rsp, _) = await client.GETAsync<GetRequestEndpoint, GetRequestRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}