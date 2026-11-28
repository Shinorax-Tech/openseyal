using System.Net;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Approvals;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Requests;

public class ConcurrentLeaveApprovalsTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task ConcurrentApprovers_WithTheirOriginalStepVersions_CommitBothDecisions()
    {
        var request = await SubmitAsync(ApprovalRequestType.Leave);
        var firstToken = await StepTokenAsync(ApprovalRequestType.Leave, request.Id);
        var secondToken = await StepTokenAsync(ApprovalRequestType.Leave, request.Id, true);
        var results = await Task.WhenAll(
                          DecideAsync(ApprovalRequestType.Leave, request.Id, firstToken),
                          DecideAsync(ApprovalRequestType.Leave, request.Id, secondToken, true));
        results.ShouldAllBe(r => r.StatusCode == HttpStatusCode.OK);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.RequestApprovalSteps.CountAsync(s => s.Status == ApprovalStepStatus.Approved)).ShouldBe(2);
            (await db.LeaveBalances.AsNoTracking().SingleAsync()).Balance.ShouldBe(9);
            (await db.LeaveTransactions.CountAsync()).ShouldBe(1);
        });
    }
}