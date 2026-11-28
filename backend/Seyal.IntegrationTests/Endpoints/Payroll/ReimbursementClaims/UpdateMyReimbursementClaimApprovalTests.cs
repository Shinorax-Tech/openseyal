using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Approvals;
using Seyal.Features.Payroll.ReimbursementClaims;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.ReimbursementClaims;

public class UpdateMyReimbursementClaimApprovalTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task EditedClaim_CancelsOldRoundAndRequiresAllApprovalsAgain()
    {
        var request = await SubmitAsync(ApprovalRequestType.ReimbursementClaim);
        (await DecideAsync(ApprovalRequestType.ReimbursementClaim, request.Id, request.Token)).StatusCode.ShouldBe(
            HttpStatusCode.OK);
        var oldStepToken = await StepTokenAsync(ApprovalRequestType.ReimbursementClaim, request.Id, true);
        var token = await TokenAsync(ApprovalRequestType.ReimbursementClaim, request.Id);
        var (http, response) = await CreateIdempotentClient()
                                   .PATCHAsync<UpdateMyReimbursementClaimEndpoint, UpdateMyReimbursementClaimRequest,
                                       ReimbursementClaimResponse>(
                                       new()
                                       {
                                           Id = request.Id, IfMatch = $"\"{token}\"",
                                           ReimbursementComponentId = ComponentId,
                                           ClaimDate = Today, ClaimedAmount = 120, Description = "Corrected amount"
                                       });
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        response.ApprovalSteps.Count.ShouldBe(4);
        var staleVote = await DecideAsync(ApprovalRequestType.ReimbursementClaim, request.Id, oldStepToken, true);
        staleVote.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        var currentStep = response.ApprovalSteps.Single(s => s.IsCurrent && s.ApproverEmployeeId == SecondApproverId);
        currentStep.ConcurrencyToken.ShouldBe(
            await StepTokenAsync(ApprovalRequestType.ReimbursementClaim, request.Id, true));
        currentStep.ConcurrencyToken.ShouldNotBe(oldStepToken);
        await ExecuteDbContextAsync(async db =>
        {
            var rounds =
                await db.ApprovalRounds.AsNoTracking().Include(r => r.Steps).OrderBy(r => r.Number).ToListAsync();
            rounds.Count.ShouldBe(2);
            rounds[0].IsCurrent.ShouldBeFalse();
            rounds[0].Status.ShouldBe(ApprovalRoundStatus.Cancelled);
            rounds[0].Steps.Count(s => s.Status == ApprovalStepStatus.Approved).ShouldBe(1);
            rounds[1].IsCurrent.ShouldBeTrue();
            rounds[1].Steps.All(s => s.Status == ApprovalStepStatus.Pending).ShouldBeTrue();
            var balance = await db.ReimbursementBalances.AsNoTracking().SingleAsync();
            balance.PendingAmount.ShouldBe(120);
            balance.ClaimedSoFar.ShouldBe(0);
        });
    }
}