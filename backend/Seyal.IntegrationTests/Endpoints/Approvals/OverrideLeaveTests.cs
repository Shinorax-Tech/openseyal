using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Approvals;
using Seyal.Features.Approvals;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Approvals;

public class OverrideLeaveApprovalTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task ScopedOverride_FinalizesWithReasonWithoutFabricatingApproverDecisions()
    {
        var request = await SubmitAsync(ApprovalRequestType.Leave);
        var client = CreateIdempotentClient();
        var (http, response) =
            await client.ReviewAsync<ApprovalDetailResponse>(
                this,
                ApprovalRequestType.Leave,
                ApprovalDecision.Approve,
                true,
                new()
                {
                    Id = request.Id, IfMatch = $"\"{request.Token}\"", Approve = true,
                    Reason = "Urgent administrative decision"
                });
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        response.ApprovalRounds.Single().OverrideActorName.ShouldBe("Test User");
        response.ApprovalSteps.ShouldAllBe(s => s.DecisionActorName == null);
        await ExecuteDbContextAsync(async db =>
        {
            var round = await db.ApprovalRounds.AsNoTracking().Include(r => r.Steps).SingleAsync();
            round.OverrideActorEmployeeId.ShouldBe(DefaultEmployeeId);
            round.OverrideReason.ShouldBe("Urgent administrative decision");
            round.Steps.All(s => s.Status == ApprovalStepStatus.Cancelled).ShouldBeTrue();
            (await db.LeaveBalances.AsNoTracking().SingleAsync()).Balance.ShouldBe(9);
        });
    }

    [Fact]
    public async Task OverrideWithoutDedicatedPermission_DoesNotChangeAnyState()
    {
        var request = await SubmitAsync(ApprovalRequestType.Leave);
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
            c.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.LeavesApprove);
        });
        var (http, _) = await client.ReviewAsync<EmptyResponse>(
                            this,
                            ApprovalRequestType.Leave,
                            ApprovalDecision.Approve,
                            true,
                            new()
                            {
                                Id = request.Id, IfMatch = $"\"{request.Token}\"", Approve = true,
                                Reason = "Needs override"
                            });
        http.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.ApprovalRounds.AsNoTracking().SingleAsync()).Status.ShouldBe(ApprovalRoundStatus.Pending);
            (await db.LeaveBalances.AsNoTracking().SingleAsync()).PendingDays.ShouldBe(1);
        });
    }

    [Theory, InlineData(0), InlineData(1), InlineData(2)]
    public async Task OverrideEndpoint_RequiresBothPermissionsForResolvedWorkflow(int permission)
    {
        var request = await SubmitAsync(ApprovalRequestType.Leave);
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());

            if (permission == 0)
                c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
            else
            {
                c.DefaultRequestHeaders.Add(
                    "X-Test-Permissions",
                    permission == 1 ? AppPermissions.ApprovalsOverride : AppPermissions.LeavesApprove);
            }
        });
        var (http, _) = await client.ReviewAsync<EmptyResponse>(
                            this,
                            ApprovalRequestType.Leave,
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