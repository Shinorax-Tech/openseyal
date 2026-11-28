using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Requests;

public class CreateLeaveAutoApprovalTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task RootWithoutRequiredRelationships_AutomaticallyApprovesAndPostsOneDebit()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.ApprovalConfigurations.RemoveRange(
                await db.ApprovalConfigurations.Where(c => c.RequestType == ApprovalRequestType.Leave).ToListAsync());
            await db.SaveChangesAsync();
        });
        var request = await SubmitAsync(ApprovalRequestType.Leave);
        await ExecuteDbContextAsync(async db =>
        {
            var leave = await db.LeaveRequests.AsNoTracking().SingleAsync(r => r.Id == request.Id);
            leave.Status.ShouldBe(RequestStatus.Approved);
            var balance = await db.LeaveBalances.AsNoTracking().SingleAsync();
            balance.Balance.ShouldBe(9);
            balance.PendingDays.ShouldBe(0);
            (await db.LeaveTransactions.CountAsync()).ShouldBe(1);
            (await db.RequestApprovalSteps.CountAsync()).ShouldBe(0);
            (await db.ApprovalRounds.AsNoTracking().SingleAsync()).Status.ShouldBe(ApprovalRoundStatus.Approved);
        });
    }
}