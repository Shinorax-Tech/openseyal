using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Approvals;
using Seyal.Features.Approvals;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Approvals;

public class GetApprovalDetailEndpointTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Theory, InlineData(ApprovalRequestType.Leave), InlineData(ApprovalRequestType.Wfh),
     InlineData(ApprovalRequestType.AttendanceRegularization), InlineData(ApprovalRequestType.ReimbursementClaim),
     InlineData(ApprovalRequestType.Resignation)]
    public async Task DetailExposesStableIdentityTypedEvidenceAndActionFields(ApprovalRequestType type)
    {
        var request = await SubmitAsync(type);
        var approvalId = await CurrentApprovalIdAsync(type, request.Id);
        var (http, detail) = await Reviewer()
                                 .GETAsync<GetApprovalDetailEndpoint, ApprovalIdRequest, ApprovalDetailResponse>(
                                     new() { ApprovalId = approvalId });
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        detail.TargetRequestId.ShouldBe(request.Id);
        detail.ApprovalId.ShouldBe(approvalId);
        detail.CurrentApprovalId.ShouldBe(approvalId);
        detail.ApprovalRounds.Single().Id.ShouldBe(approvalId);
        detail.Evidence.ShouldNotBeNull();
        detail.ApprovalSteps.Count.ShouldBe(2);
        detail.DecisionFields.ShouldContain(f
            => f.Key == "reason" && f.Decision == ApprovalDecision.Reject && f.Required);
        detail.DecisionFields.ShouldNotContain(f => f.Override);
        var expectedTerms = type switch
        {
            ApprovalRequestType.ReimbursementClaim => 1,
            ApprovalRequestType.Resignation => 2,
            _ => 0
        };
        detail.DecisionFields.Count(f => f.Key.StartsWith("terms.")).ShouldBe(expectedTerms);
        http.Headers.ETag!.Tag.ShouldBe($"\"{detail.ConcurrencyToken}\"");

        if (detail.Evidence is ReimbursementApprovalEvidence claim)
        {
            claim.Request.ClaimedAmount.ShouldBe(100);
            var amount = detail.DecisionFields.Single(f => f.Key == "terms.approvedAmount");
            amount.MoneyValue.ShouldBe(100);
            amount.Maximum.ShouldBe(100);
            amount.Currency.ShouldBe(claim.Request.Currency);
        }
    }

    [Fact]
    public async Task FixedTermsAreReadOnlyForAssignedApproversAndEditableForOverrides()
    {
        var request = await SubmitAsync(ApprovalRequestType.ReimbursementClaim);
        (await DecideAsync(ApprovalRequestType.ReimbursementClaim, request.Id, request.Token, amount: 80))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        var approvalId = await CurrentApprovalIdAsync(ApprovalRequestType.ReimbursementClaim, request.Id);
        var (_, detail) = await Reviewer(true, true)
                              .GETAsync<GetApprovalDetailEndpoint, ApprovalIdRequest, ApprovalDetailResponse>(
                                  new() { ApprovalId = approvalId });
        detail.Terms.Fixed.ShouldBeTrue();
        detail.Terms.ApprovedAmount.ShouldBe(80);
        detail.DecisionFields.Single(f => f.Key == "terms.approvedAmount" && !f.Override).ReadOnly.ShouldBeTrue();
        detail.DecisionFields.Single(f => f.Key == "terms.approvedAmount" && f.Override).ReadOnly.ShouldBeFalse();
    }

    [Fact]
    public async Task UnrelatedActorAndDeletedParentCannotReadApproval()
    {
        var request = await SubmitAsync(ApprovalRequestType.Leave);
        var approvalId = await CurrentApprovalIdAsync(ApprovalRequestType.Leave, request.Id);
        var stranger = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", Guid.NewGuid().ToString());
            c.DefaultRequestHeaders.Add("X-Test-UserId", Guid.NewGuid().ToString());
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });
        var (hidden, _) = await stranger.GETAsync<GetApprovalDetailEndpoint, ApprovalIdRequest, EmptyResponse>(
                              new() { ApprovalId = approvalId });
        hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var (unrelatedDecision, _) =
            await stranger.POSTAsync<CreateApprovalDecisionEndpoint, ApprovalDecisionRequest, EmptyResponse>(
                new()
                {
                    ApprovalId = approvalId, IfMatch = $"\"{request.Token}\"", Decision = ApprovalDecision.Approve
                });
        unrelatedDecision.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await ExecuteDbContextAsync(async db =>
        {
            db.LeaveRequests.Remove(await db.LeaveRequests.SingleAsync(r => r.Id == request.Id));
            await db.SaveChangesAsync();
        });
        var (deleted, _) = await Reviewer().GETAsync<GetApprovalDetailEndpoint, ApprovalIdRequest, EmptyResponse>(
                               new() { ApprovalId = approvalId });
        deleted.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}