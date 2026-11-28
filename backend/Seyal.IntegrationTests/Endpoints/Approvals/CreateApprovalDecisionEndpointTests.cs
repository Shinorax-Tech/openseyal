using System.Net;
using System.Text;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Approvals;
using Seyal.Features.Approvals;
using Seyal.Features.Payroll.ReimbursementClaims;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Approvals;

public class CreateApprovalDecisionEndpointTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task SupersededRoundCannotDecideReplacementEvenWithCurrentParentToken()
    {
        var request = await SubmitAsync(ApprovalRequestType.ReimbursementClaim);
        var oldApprovalId = await CurrentApprovalIdAsync(ApprovalRequestType.ReimbursementClaim, request.Id);
        (await DecideAsync(ApprovalRequestType.ReimbursementClaim, request.Id, request.Token, amount: 80))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        var (edited, updated) = await CreateIdempotentClient(request.Token)
                                    .PATCHAsync<UpdateMyReimbursementClaimEndpoint, UpdateMyReimbursementClaimRequest,
                                        ReimbursementClaimResponse>(
                                        new()
                                        {
                                            Id = request.Id, IfMatch = $"\"{request.Token}\"",
                                            ReimbursementComponentId = ComponentId,
                                            ClaimDate = Today, ClaimedAmount = 90, Description = "Corrected taxi fare"
                                        });
        edited.StatusCode.ShouldBe(HttpStatusCode.OK, await edited.Content.ReadAsStringAsync());
        updated.CurrentApprovalId.ShouldNotBe(oldApprovalId);
        var (historyHttp, history) = await Reviewer()
                                         .GETAsync<GetApprovalDetailEndpoint, ApprovalIdRequest,
                                             ApprovalDetailResponse>(new() { ApprovalId = oldApprovalId });
        historyHttp.StatusCode.ShouldBe(HttpStatusCode.OK, await historyHttp.Content.ReadAsStringAsync());
        history.IsCurrent.ShouldBeFalse();
        history.CanApprove.ShouldBeFalse();
        history.CanOverride.ShouldBeFalse();
        history.CurrentApprovalId.ShouldBe(updated.CurrentApprovalId);
        history.Terms.ApprovedAmount.ShouldBe(80);
        var (http, _) = await Reviewer()
                            .POSTAsync<CreateApprovalDecisionEndpoint, ApprovalDecisionRequest, EmptyResponse>(
                                new()
                                {
                                    ApprovalId = oldApprovalId, IfMatch = $"\"{updated.ConcurrencyToken}\"",
                                    Decision = ApprovalDecision.Approve
                                });
        http.StatusCode.ShouldBe(HttpStatusCode.Conflict, await http.Content.ReadAsStringAsync());
        await ExecuteDbContextAsync(async db =>
            (await db.RequestApprovalSteps.AsNoTracking().Where(s => s.Round.IsCurrent).ToListAsync())
            .ShouldAllBe(s => s.Status == ApprovalStepStatus.Pending));
    }

    [Fact]
    public async Task OmittedWaiverInheritsFirstApprovalAndExplicitFalseConflicts()
    {
        var request = await SubmitAsync(ApprovalRequestType.Resignation);
        var id = await CurrentApprovalIdAsync(ApprovalRequestType.Resignation, request.Id);
        var (first, _) = await Reviewer()
                             .POSTAsync<CreateApprovalDecisionEndpoint, ApprovalDecisionRequest,
                                 ApprovalDetailResponse>(
                                 new()
                                 {
                                     ApprovalId = id, IfMatch = $"\"{request.Token}\"",
                                     Decision = ApprovalDecision.Approve,
                                     Terms = new() { WaiveNoticeShortfall = true }
                                 });
        first.StatusCode.ShouldBe(HttpStatusCode.OK, await first.Content.ReadAsStringAsync());
        var token = await StepTokenAsync(ApprovalRequestType.Resignation, request.Id, true);
        var (conflict, _) = await Reviewer(true)
                                .POSTAsync<CreateApprovalDecisionEndpoint, ApprovalDecisionRequest, EmptyResponse>(
                                    new()
                                    {
                                        ApprovalId = id, IfMatch = $"\"{token}\"", Decision = ApprovalDecision.Approve,
                                        Terms = new() { WaiveNoticeShortfall = false }
                                    });
        conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var (final, result) = await Reviewer(true)
                                  .POSTAsync<CreateApprovalDecisionEndpoint, ApprovalDecisionRequest,
                                      ApprovalDetailResponse>(
                                      new()
                                      {
                                          ApprovalId = id, IfMatch = $"\"{token}\"", Decision = ApprovalDecision.Approve
                                      });
        final.StatusCode.ShouldBe(HttpStatusCode.OK, await final.Content.ReadAsStringAsync());
        result.RoundStatus.ShouldBe(ApprovalRoundStatus.Approved);
        ((ResignationApprovalEvidence)result.Evidence).Request.WaiveNoticeShortfall.ShouldBeTrue();
    }

    [Theory, InlineData("{\"decision\":\"Approve\",\"terms\":{\"approvedAmount\":5}}"),
     InlineData("{\"decision\":\"Approve\",\"terms\":{\"waiveNoticeShortfall\":false}}"),
     InlineData("{\"decision\":\"Approve\",\"terms\":{\"unknown\":5}}"),
     InlineData("{\"decision\":\"Approve\",\"unknown\":5}"), InlineData("{\"decision\":\"Reject\",\"reason\":\"   \"}"),
     InlineData("{}")]
    public async Task InvalidOrInapplicableInputDoesNotRecordVote(string body)
    {
        var request = await SubmitAsync(ApprovalRequestType.Leave);
        var id = await CurrentApprovalIdAsync(ApprovalRequestType.Leave, request.Id);
        var client = Reviewer();
        client.DefaultRequestHeaders.TryAddWithoutValidation("If-Match", $"\"{request.Token}\"");

        // Deliberate raw JSON exercises strict input deserialization rather than the typed test client.
        var response = await client.PostAsync(
                           $"/api/v1/approvals/{id}/decisions",
                           new StringContent(body, Encoding.UTF8, "application/json"));
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync());
        await ExecuteDbContextAsync(async db =>
            (await db.RequestApprovalSteps.AsNoTracking().ToListAsync()).ShouldAllBe(s
                => s.Status == ApprovalStepStatus.Pending));
    }

    [Fact]
    public async Task IdempotentReplayReturnsSameDecisionWithoutRecordingAnotherVote()
    {
        var request = await SubmitAsync(ApprovalRequestType.Leave);
        var input = new ApprovalDecisionRequest
        {
            ApprovalId = await CurrentApprovalIdAsync(ApprovalRequestType.Leave, request.Id),
            IfMatch = $"\"{request.Token}\"", Decision = ApprovalDecision.Approve
        };
        var client = Reviewer();
        var (first, _) =
            await client.POSTAsync<CreateApprovalDecisionEndpoint, ApprovalDecisionRequest, ApprovalDetailResponse>(
                input);
        var (replay, _) =
            await client.POSTAsync<CreateApprovalDecisionEndpoint, ApprovalDecisionRequest, ApprovalDetailResponse>(
                input);
        first.StatusCode.ShouldBe(HttpStatusCode.OK, await first.Content.ReadAsStringAsync());
        replay.StatusCode.ShouldBe(HttpStatusCode.OK, await replay.Content.ReadAsStringAsync());
        (await replay.Content.ReadAsStringAsync()).ShouldBe(await first.Content.ReadAsStringAsync());
        await ExecuteDbContextAsync(async db =>
            (await db.RequestApprovalSteps.AsNoTracking().CountAsync(s => s.Status == ApprovalStepStatus.Approved))
            .ShouldBe(1));
    }
}