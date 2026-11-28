using System.Net;
using FastEndpoints;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Approvals;
using Seyal.Features.Approvals;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Approvals;

public class OverrideReimbursementClaimTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task OverrideApproval_FinalizesReimbursementClaim()
    {
        var request = await SubmitAsync(ApprovalRequestType.ReimbursementClaim);
        var (http, response) = await CreateIdempotentClient()
                                   .ReviewAsync<ApprovalDetailResponse>(
                                       this,
                                       ApprovalRequestType.ReimbursementClaim,
                                       ApprovalDecision.Approve,
                                       true,
                                       new()
                                       {
                                           Id = request.Id,
                                           IfMatch = $"\"{request.Token}\"",
                                           Approve = true,
                                           Reason = "Administrative review",
                                           ApprovedAmount = 100
                                       });

        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        response.Status.ShouldBe("Approved");
        response.RequestType.ShouldBe(ApprovalRequestType.ReimbursementClaim);
        response.ApprovalSteps.ShouldAllBe(step => step.Status == ApprovalStepStatus.Cancelled);
    }

    [Theory, InlineData(0), InlineData(1), InlineData(2)]
    public async Task OverrideEndpoint_RequiresBothPermissionsForResolvedWorkflow(int permission)
    {
        var request = await SubmitAsync(ApprovalRequestType.ReimbursementClaim);
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());

            if (permission == 0)
                c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
            else
            {
                c.DefaultRequestHeaders.Add(
                    "X-Test-Permissions",
                    permission == 1 ? AppPermissions.ApprovalsOverride : AppPermissions.ReimbursementsApprove);
            }
        });
        var (http, _) =
            await client.ReviewAsync<EmptyResponse>(
                this,
                ApprovalRequestType.ReimbursementClaim,
                ApprovalDecision.Approve,
                true,
                new()
                {
                    Id = request.Id, IfMatch = $"\"{request.Token}\"", Approve = true, Reason = "Administrative review"
                });

        http.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}