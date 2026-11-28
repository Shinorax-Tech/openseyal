using System.Net;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Approvals;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.ReimbursementClaims;

public class ReimbursementApprovalTermsTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task Reimbursement_ConflictingTermsRollBackTheSecondDecision()
    {
        var request = await SubmitAsync(ApprovalRequestType.ReimbursementClaim);
        (await DecideAsync(ApprovalRequestType.ReimbursementClaim, request.Id, request.Token, amount: 80)).StatusCode
            .ShouldBe(HttpStatusCode.OK);
        var response = await DecideAsync(
                           ApprovalRequestType.ReimbursementClaim,
                           request.Id,
                           await TokenAsync(ApprovalRequestType.ReimbursementClaim, request.Id),
                           true,
                           amount: 90);
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await ExecuteDbContextAsync(async db =>
        {
            var round = await db.ApprovalRounds.AsNoTracking().Include(r => r.Steps).SingleAsync();
            round.Steps.Single(s => s.ApproverEmployeeId == SecondApproverId).Status
                 .ShouldBe(ApprovalStepStatus.Pending);
            round.ApprovedAmount.ShouldBe(80);
            var balance = await db.ReimbursementBalances.AsNoTracking().SingleAsync();
            balance.PendingAmount.ShouldBe(100);
            balance.ClaimedSoFar.ShouldBe(0);
        });
    }
}