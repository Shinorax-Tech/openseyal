using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.LeaveManagement.Balances;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Balances;

public class DeleteBalanceTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeleteBalance_ValidId_SoftDeletesAndLogsDebitTransaction()
    {
        var balanceId = Guid.Empty;
        var concurrencyToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var balance = new LeaveBalance
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                LeaveType = LeaveType.Sick,
                Balance = 8m
            };
            db.LeaveBalances.Add(balance);
            await db.SaveChangesAsync();
            balanceId = balance.Id;
            concurrencyToken = balance.xmin.ToString();
        });

        var req = new DeleteBalanceRequest
        {
            Id = balanceId,
            IfMatch = ConcurrencyTokenHelper.ToHeader(uint.Parse(concurrencyToken))
        };
        var client = CreateIdempotentClient();

        var (rsp, _) = await client.DELETEAsync<DeleteBalanceEndpoint, DeleteBalanceRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Verify entity is filtered out of standard queries
        var active = await FindEntityAsync<LeaveBalance>(balanceId);
        active.ShouldBeNull();

        // Verify soft-delete timestamp has been set on the database row
        var softDeleted = await FindEntityAsync<LeaveBalance>(balanceId, true);
        softDeleted.ShouldNotBeNull();
        softDeleted.DeletedAt.ShouldNotBeNull();

        // Verify the debit ledger transaction entry got logged correctly
        await ExecuteDbContextAsync(async db =>
        {
            var tx = await db.LeaveTransactions.IgnoreQueryFilters()
                             .OrderByDescending(lt => lt.CreatedAt)
                             .FirstOrDefaultAsync(lt
                                 => lt.EmployeeId == DefaultEmployeeId && lt.LeaveType == LeaveType.Sick);

            tx.ShouldNotBeNull();
            tx.Type.ShouldBe(LeaveTransactionType.Debit);
            tx.Change.ShouldBe(-8m);
            tx.Note.ShouldBe("Leave balance deleted");
        });
    }
}