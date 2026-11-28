using System.Net;
using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;
using Seyal.Features.Payroll.ReimbursementClaims;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.ReimbursementClaims;

public class ReimbursementClaimDecisionHardeningTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task OmittedAmountAcceptsTheFirstApproversPartialAmount()
    {
        var request = await SubmitAsync(ApprovalRequestType.ReimbursementClaim);
        (await DecideAsync(
             ApprovalRequestType.ReimbursementClaim,
             request.Id,
             request.Token,
             amount: 80)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var (http, result) = await Reviewer(true)
                                 .ReviewAsync<ReimbursementClaimResponse>(
                                     this,
                                     ApprovalRequestType.ReimbursementClaim,
                                     ApprovalDecision.Approve,
                                     false,
                                     new()
                                     {
                                         Id = request.Id,
                                         IfMatch =
                                             $"\"{await TokenAsync(ApprovalRequestType.ReimbursementClaim, request.Id)}\""
                                     });
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        result.Status.ShouldBe(RequestStatus.Approved);
        result.ApprovedAmount.ShouldBe(80);
        result.ReservedAmount.ShouldBe(0);
        result.ApprovalSteps.Count(s => s.Status == ApprovalStepStatus.Approved)
              .ShouldBe(2);
        await ExecuteDbContextAsync(async db =>
        {
            var balance = await db.ReimbursementBalances.AsNoTracking()
                                  .SingleAsync();
            balance.ClaimedSoFar.ShouldBe(80);
            balance.PendingAmount.ShouldBe(0);
            balance.AvailableBalance.ShouldBe(920);
        });
    }

    [Fact]
    public async Task DomainErrorsUseTheConfiguredProblemDetailsContract()
    {
        var request = await SubmitAsync(ApprovalRequestType.ReimbursementClaim);
        var (http, _) = await Reviewer()
                            .ReviewAsync<EmptyResponse>(
                                this,
                                ApprovalRequestType.ReimbursementClaim,
                                ApprovalDecision.Approve,
                                false,
                                new()
                                {
                                    Id = request.Id,
                                    IfMatch = "\"1\""
                                });
        http.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        http.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        using var json = JsonDocument.Parse(await http.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("status")
            .GetInt32()
            .ShouldBe(412);
        json.RootElement.GetProperty("type")
            .GetString()
            .ShouldNotBeNullOrWhiteSpace();
        json.RootElement.GetProperty("instance")
            .GetString()
            .ShouldContain(
                (await CurrentApprovalIdAsync(ApprovalRequestType.ReimbursementClaim, request.Id)).ToString());
        json.RootElement.GetProperty("detail")
            .GetString()
            .ShouldContain("changed concurrently");
    }
}