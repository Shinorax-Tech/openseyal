using System.Net;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Approvals;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.ReimbursementClaims;

public class RejectReimbursementClaimParallelApprovalTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task ReimbursementClaim_RejectionCancelsRemainingStepsAndReleasesReservations()
    {
        var type = ApprovalRequestType.ReimbursementClaim;
        var request = await SubmitAsync(type);
        var response = await DecideAsync(type, request.Id, request.Token, approve: false);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        await ExecuteDbContextAsync(async db =>
        {
            var round = await db.ApprovalRounds.AsNoTracking().Include(r => r.Steps)
                                .SingleAsync(r => r.TargetRequestId == request.Id);
            round.Status.ShouldBe(ApprovalRoundStatus.Rejected);
            round.Steps.Count(s => s.Status == ApprovalStepStatus.Rejected).ShouldBe(1);
            round.Steps.Count(s => s.Status == ApprovalStepStatus.Cancelled).ShouldBe(1);

            if (type == ApprovalRequestType.Leave)
            {
                var b = await db.LeaveBalances.AsNoTracking().SingleAsync();
                b.Balance.ShouldBe(10);
                b.PendingDays.ShouldBe(0);
            }

            if (type == ApprovalRequestType.Wfh)
            {
                var b = await db.WfhBalances.AsNoTracking().SingleAsync();
                b.UsedDays.ShouldBe(0);
                b.PendingDays.ShouldBe(0);
            }
            (await db.AttendanceSessions.CountAsync()).ShouldBe(0);
            (await db.EmployeeSeparations.CountAsync()).ShouldBe(0);

            if (type == ApprovalRequestType.ReimbursementClaim)
            {
                var balance = await db.ReimbursementBalances.AsNoTracking().SingleAsync();
                balance.PendingAmount.ShouldBe(0);
                balance.ClaimedSoFar.ShouldBe(0);
            }
        });
    }
}