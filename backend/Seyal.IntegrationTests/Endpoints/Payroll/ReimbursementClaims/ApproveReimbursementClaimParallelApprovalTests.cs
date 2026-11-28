using System.Net;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Approvals;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.ReimbursementClaims;

public class ApproveReimbursementClaimParallelApprovalTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task ReimbursementClaim_ApproveWaitsForAllApprovers()
    {
        var type = ApprovalRequestType.ReimbursementClaim;
        var request = await SubmitAsync(type);
        var firstToken = await StepTokenAsync(type, request.Id);
        var secondToken = await StepTokenAsync(type, request.Id, true);
        var first = await DecideAsync(type, request.Id, firstToken);
        first.StatusCode.ShouldBe(HttpStatusCode.OK, await first.Content.ReadAsStringAsync());
        await ExecuteDbContextAsync(async db =>
        {
            var round = await db.ApprovalRounds.AsNoTracking().Include(r => r.Steps)
                                .SingleAsync(r => r.TargetRequestId == request.Id);
            round.Status.ShouldBe(ApprovalRoundStatus.Pending);
            round.Steps.Count(s => s.Status == ApprovalStepStatus.Approved).ShouldBe(1);
            round.Steps.Count(s => s.Status == ApprovalStepStatus.Pending).ShouldBe(1);

            if (type == ApprovalRequestType.Leave)
            {
                var b = await db.LeaveBalances.AsNoTracking().SingleAsync();
                b.Balance.ShouldBe(10);
                b.PendingDays.ShouldBe(1);
            }
            if (type == ApprovalRequestType.AttendanceRegularization)
                (await db.AttendanceSessions.CountAsync()).ShouldBe(0);

            if (type == ApprovalRequestType.ReimbursementClaim)
            {
                var balance = await db.ReimbursementBalances.AsNoTracking().SingleAsync();
                balance.PendingAmount.ShouldBe(100);
                balance.ClaimedSoFar.ShouldBe(0);
            }
            if (type == ApprovalRequestType.Resignation)
                (await db.EmployeeSeparations.CountAsync()).ShouldBe(0);
        });
        (await TokenAsync(type, request.Id)).ShouldBe(request.Token);
        (await StepTokenAsync(type, request.Id, true)).ShouldBe(secondToken);
        var second = await DecideAsync(type, request.Id, secondToken, true);
        second.StatusCode.ShouldBe(HttpStatusCode.OK, await second.Content.ReadAsStringAsync());
        await ExecuteDbContextAsync(async db =>
        {
            var round = await db.ApprovalRounds.AsNoTracking().Include(r => r.Steps)
                                .SingleAsync(r => r.TargetRequestId == request.Id);
            round.Status.ShouldBe(ApprovalRoundStatus.Approved);
            round.Steps.All(s => s.Status == ApprovalStepStatus.Approved).ShouldBeTrue();
            round.Steps.Select(s => s.DecisionActorEmployeeId).Order()
                 .ShouldBe(new Guid?[] { DefaultApproverId, SecondApproverId }.Order());
            if (type == ApprovalRequestType.Leave)
                (await db.LeaveRequests.AsNoTracking().SingleAsync()).ApprovedById.ShouldBe(SecondApproverId);

            if (type == ApprovalRequestType.Leave)
            {
                var b = await db.LeaveBalances.AsNoTracking().SingleAsync();
                b.Balance.ShouldBe(9);
                b.PendingDays.ShouldBe(0);
                (await db.LeaveTransactions.CountAsync()).ShouldBe(1);
            }

            if (type == ApprovalRequestType.Wfh)
            {
                var b = await db.WfhBalances.AsNoTracking().SingleAsync();
                b.UsedDays.ShouldBe(1);
                b.PendingDays.ShouldBe(0);
            }
            if (type == ApprovalRequestType.AttendanceRegularization)
                (await db.AttendanceSessions.CountAsync()).ShouldBe(1);
            if (type == ApprovalRequestType.ReimbursementClaim)
                (await db.ReimbursementBalances.AsNoTracking().SingleAsync()).ClaimedSoFar.ShouldBe(100);
            if (type == ApprovalRequestType.Resignation)
                (await db.EmployeeSeparations.CountAsync()).ShouldBe(1);
        });
    }
}