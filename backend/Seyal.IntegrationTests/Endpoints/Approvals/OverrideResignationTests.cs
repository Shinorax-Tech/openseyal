using System.Net;
using FastEndpoints;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Approvals;
using Seyal.Features.Approvals;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Approvals;

public class OverrideResignationTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task OverrideApproval_FinalizesResignationRequest()
    {
        var request = await SubmitAsync(ApprovalRequestType.Resignation);
        var (http, response) = await CreateIdempotentClient()
                                   .ReviewAsync<ApprovalDetailResponse>(
                                       this,
                                       ApprovalRequestType.Resignation,
                                       ApprovalDecision.Approve,
                                       true,
                                       new()
                                       {
                                           Id = request.Id,
                                           IfMatch = $"\"{request.Token}\"",
                                           Approve = true,
                                           Reason = "Administrative review",
                                           ApprovedLastWorkingDay = Today.AddDays(30)
                                       });

        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        response.Status.ShouldBe("Approved");
        response.RequestType.ShouldBe(ApprovalRequestType.Resignation);
        response.ApprovalSteps.ShouldAllBe(step => step.Status == ApprovalStepStatus.Cancelled);
    }

    [Theory, InlineData(0), InlineData(1), InlineData(2)]
    public async Task OverrideEndpoint_RequiresBothPermissionsForResolvedWorkflow(int permission)
    {
        var request = await SubmitAsync(ApprovalRequestType.Resignation);
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());

            if (permission == 0)
                c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
            else
            {
                c.DefaultRequestHeaders.Add(
                    "X-Test-Permissions",
                    permission == 1 ? AppPermissions.ApprovalsOverride : AppPermissions.ResignationsApprove);
            }
        });
        var (http, _) = await client.ReviewAsync<EmptyResponse>(
                            this,
                            ApprovalRequestType.Resignation,
                            ApprovalDecision.Approve,
                            true,
                            new()
                            {
                                Id = request.Id, IfMatch = $"\"{request.Token}\"", Approve = true,
                                Reason = "Administrative review"
                            });

        http.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}