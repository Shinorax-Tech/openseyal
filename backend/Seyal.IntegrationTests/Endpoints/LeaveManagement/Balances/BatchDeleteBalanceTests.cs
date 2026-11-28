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

public class BatchDeleteBalanceTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task BatchDeleteBalance_ValidIds_SoftDeletesAndLogsDebitTransactions()
    {
        var balance1Id = Guid.Empty;
        var balance2Id = Guid.Empty;
        var token1 = string.Empty;
        var token2 = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var balance1 = new LeaveBalance
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, LeaveType = LeaveType.Sick,
                Balance = 5m
            };
            var balance2 = new LeaveBalance
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, LeaveType = LeaveType.Casual,
                Balance = 3m
            };
            await db.LeaveBalances.AddRangeAsync(balance1, balance2);
            await db.SaveChangesAsync();

            balance1Id = balance1.Id;
            balance2Id = balance2.Id;
            token1 = balance1.xmin.ToString();
            token2 = balance2.xmin.ToString();
        });

        var req = new BatchDeleteBalanceRequest
        {
            Items =
            [
                new() { Id = balance1Id, IfMatch = token1 },
                new() { Id = balance2Id, IfMatch = token2 }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<BatchDeleteBalanceEndpoint, BatchDeleteBalanceRequest, BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(2);
        res.Successful.Count.ShouldBe(2);
        res.Failed.ShouldBeEmpty();

        // Verify standard reads are empty (hidden from standard queries)
        var active1 = await FindEntityAsync<LeaveBalance>(balance1Id);
        var active2 = await FindEntityAsync<LeaveBalance>(balance2Id);
        active1.ShouldBeNull();
        active2.ShouldBeNull();

        // Verify soft-deleted rows still exist with DeletedAt populated
        var softDeleted1 = await FindEntityAsync<LeaveBalance>(balance1Id, true);
        var softDeleted2 = await FindEntityAsync<LeaveBalance>(balance2Id, true);
        softDeleted1.ShouldNotBeNull();
        softDeleted1.DeletedAt.ShouldNotBeNull();
        softDeleted2.ShouldNotBeNull();
        softDeleted2.DeletedAt.ShouldNotBeNull();

        // Verify ledger transactions
        await ExecuteDbContextAsync(async db =>
        {
            var transactions = await db.LeaveTransactions.IgnoreQueryFilters()
                                       .Where(t => t.EmployeeId == DefaultEmployeeId)
                                       .ToListAsync();

            transactions.Count.ShouldBe(2);
            transactions.ShouldContain(t =>
                t.LeaveType == LeaveType.Sick && t.Type == LeaveTransactionType.Debit && t.Change == -5m);
            transactions.ShouldContain(t =>
                t.LeaveType == LeaveType.Casual && t.Type == LeaveTransactionType.Debit && t.Change == -3m);
        });
    }

    [Fact]
    public async Task BatchDeleteBalance_PartialSuccess_ReturnsCorrectMultiStatus()
    {
        var balanceId = Guid.Empty;
        var concurrencyToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var balance = new LeaveBalance
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, LeaveType = LeaveType.Earned,
                Balance = 10m
            };
            db.LeaveBalances.Add(balance);
            await db.SaveChangesAsync();
            balanceId = balance.Id;
            concurrencyToken = balance.xmin.ToString();
        });

        var fakeId = Guid.NewGuid();

        var req = new BatchDeleteBalanceRequest
        {
            Items =
            [
                new() { Id = balanceId, IfMatch = concurrencyToken },
                new() { Id = fakeId } // Fails
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<BatchDeleteBalanceEndpoint, BatchDeleteBalanceRequest, BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(2);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(1);

        res.Successful.First().Id.ShouldBe(balanceId);
        res.Failed.First().Status.ShouldBe(404);
        res.Failed.First().Index.ShouldBe(1);
    }
}