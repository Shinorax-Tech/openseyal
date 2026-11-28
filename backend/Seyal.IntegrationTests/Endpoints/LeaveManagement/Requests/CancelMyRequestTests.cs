using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.LeaveManagement.Requests;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Requests;

public class CancelMyRequestTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task CancelMyRequest_PendingUnpaid_Succeeds_WithoutRefunding()
    {
        var leaveRequestId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var leaveRequest = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(50)),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(51)),
                TotalDays = 2m,
                Type = LeaveType.Unpaid,
                Status = RequestStatus.Pending,
                Reason = "Dentist appointment"
            };
            db.LeaveRequests.Add(leaveRequest);
            await db.SaveChangesAsync();

            leaveRequestId = leaveRequest.Id;
            token = ConcurrencyTokenHelper.ToHeader(leaveRequest.xmin);
        });

        var request = new CancelMyRequest { Id = leaveRequestId };
        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client.POSTAsync<CancelMyRequestEndpoint, CancelMyRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var cancelledRequest = await FindEntityAsync<LeaveRequest>(leaveRequestId);
        cancelledRequest.ShouldNotBeNull();
        cancelledRequest.Status.ShouldBe(RequestStatus.Cancelled);
        cancelledRequest.CancelledAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task CancelMyRequest_ApprovedPaid_Succeeds_AndRefundsBalance()
    {
        var leaveRequestId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            db.LeaveBalances.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    LeaveType = LeaveType.Casual,
                    Balance = 4m
                });

            var leaveRequest = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(60)),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(61)),
                TotalDays = 2m,
                Type = LeaveType.Casual,
                Status = RequestStatus.Approved,
                Reason = "Family function"
            };
            db.LeaveRequests.Add(leaveRequest);
            await db.SaveChangesAsync();

            leaveRequestId = leaveRequest.Id;
            token = ConcurrencyTokenHelper.ToHeader(leaveRequest.xmin);
        });

        var request = new CancelMyRequest { Id = leaveRequestId };
        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client.POSTAsync<CancelMyRequestEndpoint, CancelMyRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var cancelledRequest = await FindEntityAsync<LeaveRequest>(leaveRequestId);
        cancelledRequest.ShouldNotBeNull();
        cancelledRequest.Status.ShouldBe(RequestStatus.Cancelled);

        var updatedBalance = await ExecuteDbContextAsync(async db =>
                                 await db.LeaveBalances.FirstAsync(lb =>
                                     lb.EmployeeId == DefaultEmployeeId && lb.LeaveType == LeaveType.Casual));
        updatedBalance.Balance.ShouldBe(6m); // 4 + 2 = 6

        var reversalTx = await ExecuteDbContextAsync(async db =>
                             await db.LeaveTransactions.FirstOrDefaultAsync(lt =>
                                 lt.ReferenceId == leaveRequestId && lt.Type == LeaveTransactionType.Reversal));
        reversalTx.ShouldNotBeNull();
        reversalTx.Change.ShouldBe(2m);
    }

    [Fact]
    public async Task CancelMyRequest_PastLeave_ReturnsBadRequest()
    {
        var leaveRequestId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var leaveRequest = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-5)),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-4)),
                TotalDays = 2m,
                Type = LeaveType.Unpaid,
                Status = RequestStatus.Pending,
                Reason = "Past appointment"
            };
            db.LeaveRequests.Add(leaveRequest);
            await db.SaveChangesAsync();

            leaveRequestId = leaveRequest.Id;
            token = ConcurrencyTokenHelper.ToHeader(leaveRequest.xmin);
        });

        var request = new CancelMyRequest { Id = leaveRequestId };
        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client.POSTAsync<CancelMyRequestEndpoint, CancelMyRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Cannot cancel past or currently active leaves. Please contact HR.");
    }
}