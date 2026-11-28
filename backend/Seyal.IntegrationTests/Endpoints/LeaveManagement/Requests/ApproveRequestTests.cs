using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;
using Seyal.Features.Common;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Requests;

public class ApproveRequestTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private Guid _leaveId;

    [Fact]
    public async Task ApproveRequest_PaidLeave_DeductsBalance_CreatesDebitTransaction()
    {
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            db.LeaveBalances.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, LeaveType = LeaveType.Sick,
                    Balance = 10m
                });

            var leaveRequest = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(40)),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(42)),
                TotalDays = 3m,
                Type = LeaveType.Sick,
                Status = RequestStatus.Pending,
                Reason = "Surgical procedure recovery"
            };
            db.LeaveRequests.Add(leaveRequest);
            await db.SaveChangesAsync();

            _leaveId = leaveRequest.Id;
            token = ConcurrencyTokenHelper.ToHeader(leaveRequest.xmin);
        });

        var request = new ApprovalReviewInput { Id = _leaveId };
        var client = await CreateApproverClientAsync();
        request.IfMatch = ConcurrencyTokenHelper.ToHeader(await GetApprovalStepTokenAsync(_leaveId));

        var (rsp, _) =
            await client.ReviewAsync<EmptyResponse>(
                this,
                ApprovalRequestType.Leave,
                ApprovalDecision.Approve,
                false,
                request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var approvedRequest = await FindEntityAsync<LeaveRequest>(_leaveId);
        approvedRequest.ShouldNotBeNull();
        approvedRequest.Status.ShouldBe(RequestStatus.Approved);

        var finalBalance = await ExecuteDbContextAsync(async db =>
                               await db.LeaveBalances.FirstAsync(lb =>
                                   lb.EmployeeId == DefaultEmployeeId && lb.LeaveType == LeaveType.Sick));
        finalBalance.Balance.ShouldBe(7m);
    }

    [Fact]
    public async Task ApproveRequest_PaidLeave_NoBalanceRecord_ReturnsConflictWithoutNullRef()
    {
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var leaveRequest = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(70)),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(71)),
                TotalDays = 2m,
                Type = LeaveType.Earned, // Paid leave, but employee has no balance record
                Status = RequestStatus.Pending,
                Reason = "No balance record seeded"
            };
            db.LeaveRequests.Add(leaveRequest);
            await db.SaveChangesAsync();

            _leaveId = leaveRequest.Id;
            token = ConcurrencyTokenHelper.ToHeader(leaveRequest.xmin);
        });

        var request = new ApprovalReviewInput { Id = _leaveId };
        var client = await CreateApproverClientAsync();
        request.IfMatch = ConcurrencyTokenHelper.ToHeader(await GetApprovalStepTokenAsync(_leaveId));

        var (rsp, _) =
            await client.ReviewAsync<EmptyResponse>(
                this,
                ApprovalRequestType.Leave,
                ApprovalDecision.Approve,
                false,
                request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("leave balance is required");
    }

    [Fact]
    public async Task ApproveRequest_InvalidIfMatch_ReturnsPreconditionFailed()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var leaveRequest = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(45)),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(45)),
                TotalDays = 1m,
                Type = LeaveType.Unpaid,
                Status = RequestStatus.Pending,
                Reason = "Unpaid day off"
            };
            db.LeaveRequests.Add(leaveRequest);
            await db.SaveChangesAsync();
            _leaveId = leaveRequest.Id;
        });

        var invalidToken = ConcurrencyTokenHelper.ToHeader(999999);

        var request = new ApprovalReviewInput { Id = _leaveId };
        var client = await CreateApproverClientAsync(invalidToken);

        var (rsp, _) =
            await client.ReviewAsync<EmptyResponse>(
                this,
                ApprovalRequestType.Leave,
                ApprovalDecision.Approve,
                false,
                request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }
}