using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;
using Seyal.Features.Common;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Requests;

public class RejectRequestTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task RejectRequest_PendingRequest_Succeeds()
    {
        var leaveRequestId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var request = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(6)),
                TotalDays = 2m,
                Type = LeaveType.Casual,
                Status = RequestStatus.Pending,
                Reason = "Holiday"
            };
            db.LeaveBalances.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    LeaveType = LeaveType.Casual, Balance = 10
                });
            db.LeaveRequests.Add(request);
            await db.SaveChangesAsync();

            leaveRequestId = request.Id;
            token = ConcurrencyTokenHelper.ToHeader(request.xmin);
        });

        var req = new ApprovalReviewInput
        {
            Id = leaveRequestId,
            Reason = "Team needs coverage"
        };

        var client = await CreateApproverClientAsync();
        req.IfMatch = ConcurrencyTokenHelper.ToHeader(await GetApprovalStepTokenAsync(leaveRequestId));

        var (rsp, _) = await client.ReviewAsync<EmptyResponse>(
                           this,
                           ApprovalRequestType.Leave,
                           ApprovalDecision.Reject,
                           false,
                           req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK, await rsp.Content.ReadAsStringAsync());

        var verified = await FindEntityAsync<LeaveRequest>(leaveRequestId);
        verified.ShouldNotBeNull();
        verified.Status.ShouldBe(RequestStatus.Rejected);
        verified.RejectedReason.ShouldBe("Team needs coverage");
        verified.RejectedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task RejectRequest_AlreadyApproved_ReturnsConflict()
    {
        var leaveRequestId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var request = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(6)),
                TotalDays = 2m,
                Type = LeaveType.Casual,
                Status = RequestStatus.Approved,
                Reason = "Holiday"
            };
            db.LeaveRequests.Add(request);
            await db.SaveChangesAsync();
            await SeedCompletedApprovalAsync(db, request, true);

            leaveRequestId = request.Id;
            token = ConcurrencyTokenHelper.ToHeader(request.xmin);
        });

        var req = new ApprovalReviewInput
        {
            Id = leaveRequestId,
            Reason = "Too late"
        };

        var client = await CreateApproverClientAsync(token);

        var (rsp, _) = await client.ReviewAsync<EmptyResponse>(
                           this,
                           ApprovalRequestType.Leave,
                           ApprovalDecision.Reject,
                           false,
                           req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("The approval round is completed or superseded.");
    }

    [Fact]
    public async Task RejectRequest_ConcurrencyMismatch_ReturnsPreconditionFailed()
    {
        var leaveRequestId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var request = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(6)),
                TotalDays = 2m,
                Type = LeaveType.Casual,
                Status = RequestStatus.Pending,
                Reason = "Holiday"
            };
            db.LeaveRequests.Add(request);
            await db.SaveChangesAsync();
            leaveRequestId = request.Id;
        });

        var req = new ApprovalReviewInput
        {
            Id = leaveRequestId,
            Reason = "Wait"
        };

        var fakeToken = ConcurrencyTokenHelper.ToHeader(999999);
        var client = await CreateApproverClientAsync(fakeToken);

        var (rsp, _) = await client.ReviewAsync<EmptyResponse>(
                           this,
                           ApprovalRequestType.Leave,
                           ApprovalDecision.Reject,
                           false,
                           req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }
}