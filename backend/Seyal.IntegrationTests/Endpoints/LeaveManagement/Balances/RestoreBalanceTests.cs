using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.LeaveManagement.Balances;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Balances;

public class RestoreBalanceTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task RestoreBalance_SoftDeletedRecord_RestoresSuccessfullyAndCreditsLedger()
    {
        var deletedBalanceId = Guid.Empty;
        var deletedBalanceToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var deletedBalance = new LeaveBalance
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                LeaveType = LeaveType.Casual,
                Balance = 10m,
                PendingDays = 2m,
                DeletedAt = DateTime.UtcNow // Soft deleted
            };
            db.LeaveBalances.Add(deletedBalance);
            await db.SaveChangesAsync();
            deletedBalanceId = deletedBalance.Id;
            deletedBalanceToken = deletedBalance.xmin.ToString();
        });

        var req = new RestoreBalanceRequest { Id = deletedBalanceId };
        var client = CreateIdempotentClient(deletedBalanceToken);

        var (rsp, response) =
            await client.POSTAsync<RestoreBalanceEndpoint, RestoreBalanceRequest, EmployeeBalanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.AccruedBalance.ShouldBe(10m);
        response.PendingDays.ShouldBe(2m);
        response.AvailableBalance.ShouldBe(8m);

        // Verify record is active again and contains its restored balance value
        var restored = await FindEntityAsync<LeaveBalance>(deletedBalanceId);
        restored.ShouldNotBeNull();
        restored.DeletedAt.ShouldBeNull();
        restored.Balance.ShouldBe(10m);

        // Verify credit transaction logged correctly
        await ExecuteDbContextAsync(async db =>
        {
            var tx = await db.LeaveTransactions.FirstOrDefaultAsync(lt =>
                         lt.EmployeeId == DefaultEmployeeId && lt.LeaveType == LeaveType.Casual);
            tx.ShouldNotBeNull();
            tx.Type.ShouldBe(LeaveTransactionType.Credit);
            tx.Change.ShouldBe(10m);
            tx.Note.ShouldBe("Leave balance restored");
        });
    }
}