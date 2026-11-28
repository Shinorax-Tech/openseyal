using System.Net;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Approvals;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services.Approvals;

public class ApprovalStepConcurrencyTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Theory, InlineData(ApprovalRequestType.Leave), InlineData(ApprovalRequestType.Wfh),
     InlineData(ApprovalRequestType.AttendanceRegularization), InlineData(ApprovalRequestType.ReimbursementClaim),
     InlineData(ApprovalRequestType.Resignation)]
    public async Task ConcurrentVotes_KeepBothOriginalStepTokensValid_AndFinalizeOnce(ApprovalRequestType type)
    {
        var request = await SubmitAsync(type);
        var firstToken = await StepTokenAsync(type, request.Id);
        var secondToken = await StepTokenAsync(type, request.Id, true);

        var responses = await Task.WhenAll(
                            DecideAsync(type, request.Id, firstToken),
                            DecideAsync(type, request.Id, secondToken, true));

        foreach (var response in responses)
            response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await TokenAsync(type, request.Id)).ShouldNotBe(request.Token);
        await ExecuteDbContextAsync(async db =>
        {
            var round = await db.ApprovalRounds.AsNoTracking().Include(r => r.Steps)
                                .SingleAsync(r => r.TargetRequestId == request.Id && r.IsCurrent);
            round.Status.ShouldBe(ApprovalRoundStatus.Approved);
            round.Steps.ShouldAllBe(s => s.Status == ApprovalStepStatus.Approved);

            if (type == ApprovalRequestType.Leave)
            {
                (await db.LeaveTransactions.CountAsync(t => t.ReferenceId == request.Id)).ShouldBe(1);
                var balance = await db.LeaveBalances.AsNoTracking().SingleAsync();
                balance.Balance.ShouldBe(9);
                balance.PendingDays.ShouldBe(0);
            }
        });
    }

    [Theory, InlineData(ApprovalRequestType.Leave), InlineData(ApprovalRequestType.Wfh),
     InlineData(ApprovalRequestType.AttendanceRegularization), InlineData(ApprovalRequestType.ReimbursementClaim),
     InlineData(ApprovalRequestType.Resignation)]
    public async Task ReusingAChangedStepToken_RejectsDuplicateWithoutChangingAnotherVote(ApprovalRequestType type)
    {
        var request = await SubmitAsync(type);
        var firstToken = await StepTokenAsync(type, request.Id);
        var secondToken = await StepTokenAsync(type, request.Id, true);
        (await DecideAsync(type, request.Id, firstToken)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var duplicate = await DecideAsync(type, request.Id, firstToken);

        // Initial steps and their parent can share the submission transaction xmin.
        // A matching parent token passes version validation, then the completed step returns 409.
        duplicate.StatusCode.ShouldBe(
            firstToken == request.Token
                ? HttpStatusCode.Conflict
                : HttpStatusCode.PreconditionFailed,
            await duplicate.Content.ReadAsStringAsync());
        (await StepTokenAsync(type, request.Id, true)).ShouldBe(secondToken);
        (await TokenAsync(type, request.Id)).ShouldBe(request.Token);
    }
}