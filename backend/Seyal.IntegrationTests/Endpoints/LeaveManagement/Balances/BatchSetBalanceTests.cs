using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.LeaveManagement.Balances;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Balances;

public class BatchSetBalanceTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task BatchSetBalance_AllValidItems_SucceedsWith207MultiStatus()
    {
        var req = new BatchSetBalanceRequest
        {
            Balances =
            [
                new()
                {
                    EmployeeId = DefaultEmployeeId, LeaveType = LeaveType.Sick, Days = 8m, Note = "Alloc Sick"
                },
                new()
                {
                    EmployeeId = DefaultEmployeeId, LeaveType = LeaveType.Casual, Days = 12m,
                    Note = "Alloc Casual"
                }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.POSTAsync<BatchSetBalanceEndpoint, BatchSetBalanceRequest, BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(2);
        res.Successful.Count.ShouldBe(2);
        res.Failed.Count.ShouldBe(0);

        await ExecuteDbContextAsync(async db =>
        {
            var balances = await db.LeaveBalances.AsNoTracking().Where(lb => lb.EmployeeId == DefaultEmployeeId)
                                   .ToListAsync();
            balances.Count.ShouldBe(2);
            balances.First(b => b.LeaveType == LeaveType.Sick).Balance.ShouldBe(8m);
            balances.First(b => b.LeaveType == LeaveType.Casual).Balance.ShouldBe(12m);
            foreach (var success in res.Successful)
                success.ConcurrencyToken.ShouldBe(balances.Single(b => b.Id == success.Id).xmin.ToString());

            var transactions = await db.LeaveTransactions.AsNoTracking().Where(lt => lt.EmployeeId == DefaultEmployeeId)
                                       .ToListAsync();
            transactions.Count.ShouldBe(2);
        });

        req.Balances[0].Days = -2m;
        req.Balances[1].Days = 3m;
        foreach (var success in res.Successful)
            req.Balances[success.Index].IfMatch = success.ConcurrencyToken;

        var (repeatRsp, repeatRes) = await CreateIdempotentClient()
                                         .POSTAsync<BatchSetBalanceEndpoint, BatchSetBalanceRequest,
                                             BatchOperationResponse>(req);
        repeatRsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        repeatRes.Failed.ShouldBeEmpty();
        repeatRes.Successful.Count.ShouldBe(2);

        await ExecuteDbContextAsync(async db =>
        {
            var balances = await db.LeaveBalances.AsNoTracking().Where(lb => lb.EmployeeId == DefaultEmployeeId)
                                   .ToListAsync();
            balances.First(b => b.LeaveType == LeaveType.Sick).Balance.ShouldBe(6m);
            balances.First(b => b.LeaveType == LeaveType.Casual).Balance.ShouldBe(15m);

            foreach (var success in repeatRes.Successful)
            {
                success.Status.ShouldBe(200);
                success.ConcurrencyToken.ShouldBe(balances.Single(b => b.Id == success.Id).xmin.ToString());
            }

            (await db.LeaveTransactions.CountAsync(t => t.EmployeeId == DefaultEmployeeId)).ShouldBe(4);
        });
    }

    [Fact]
    public async Task BatchSetBalance_DuplicateCombinationInPayload_FailsItemButSavesOthers()
    {
        var req = new BatchSetBalanceRequest
        {
            Balances =
            [
                new()
                {
                    EmployeeId = DefaultEmployeeId, LeaveType = LeaveType.Earned, Days = 5m, Note = "First"
                },
                new()
                {
                    EmployeeId = DefaultEmployeeId, LeaveType = LeaveType.Earned, Days = 10m,
                    Note = "Second (Duplicate)"
                } // Fails
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.POSTAsync<BatchSetBalanceEndpoint, BatchSetBalanceRequest, BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(2);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(1);

        res.Successful.First().Index.ShouldBe(0);

        var failure = res.Failed.First();
        failure.Index.ShouldBe(1);
        failure.Status.ShouldBe(400);
        failure.Errors["Duplicate"]
               .ShouldContain("Multiple updates for the same employee and leave type in one batch are not allowed.");
    }

    [Fact]
    public async Task BatchSetBalance_NonExistentEmployee_FailsItem()
    {
        var fakeEmployeeId = Guid.NewGuid();

        var req = new BatchSetBalanceRequest
        {
            Balances =
            [
                new() { EmployeeId = fakeEmployeeId, LeaveType = LeaveType.Sick, Days = 5m }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.POSTAsync<BatchSetBalanceEndpoint, BatchSetBalanceRequest, BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(1);
        res.Successful.Count.ShouldBe(0);
        res.Failed.Count.ShouldBe(1);

        var failure = res.Failed.First();
        failure.Status.ShouldBe(404);
        failure.Errors["EmployeeId"].ShouldContain("Employee not found.");
    }
}