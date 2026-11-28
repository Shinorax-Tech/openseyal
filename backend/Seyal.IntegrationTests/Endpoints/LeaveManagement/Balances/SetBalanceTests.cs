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

public class SetBalanceTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task SetBalance_NewRecord_InitializesSuccessfullyAndCreatesCreditTransaction()
    {
        var req = new SetBalanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            LeaveType = LeaveType.Casual,
            Days = 15m,
            Note = "Onboarding Casual Allocation"
        };

        var client = CreateIdempotentClient();

        var (rsp, response) =
            await client.POSTAsync<SetBalanceEndpoint, SetBalanceRequest, EmployeeBalanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.AccruedBalance.ShouldBe(15m);
        response.PendingDays.ShouldBe(0m);
        response.AvailableBalance.ShouldBe(15m);

        await ExecuteDbContextAsync(async db =>
        {
            var balance = await db.LeaveBalances.AsNoTracking()
                                  .FirstOrDefaultAsync(lb
                                      => lb.EmployeeId == DefaultEmployeeId && lb.LeaveType == LeaveType.Casual);
            balance.ShouldNotBeNull();
            balance.Balance.ShouldBe(15m);

            var ledger = await db.LeaveTransactions.AsNoTracking()
                                 .FirstOrDefaultAsync(lt
                                     => lt.EmployeeId == DefaultEmployeeId && lt.LeaveType == LeaveType.Casual);
            ledger.ShouldNotBeNull();
            ledger.Type.ShouldBe(LeaveTransactionType.Credit);
            ledger.Change.ShouldBe(15m);
            ledger.Note.ShouldBe("Onboarding Casual Allocation");
        });
    }

    [Fact]
    public async Task SetBalance_ExistingRecord_OverridesSuccessfullyAndCreatesCorrectDiffTransaction()
    {
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var existing = new LeaveBalance
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, LeaveType = LeaveType.Earned,
                Balance = 10m, PendingDays = 1.5m
            };
            db.LeaveBalances.Add(existing);
            await db.SaveChangesAsync();
            token = ConcurrencyTokenHelper.ToHeader(existing.xmin);
        });

        var req = new SetBalanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            LeaveType = LeaveType.Earned,
            Days = -7m,
            Note = "Manual correction"
        };

        var client = CreateIdempotentClient(token);

        var (rsp, response) =
            await client.POSTAsync<SetBalanceEndpoint, SetBalanceRequest, EmployeeBalanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.AccruedBalance.ShouldBe(3m);
        response.PendingDays.ShouldBe(1.5m);
        response.AvailableBalance.ShouldBe(1.5m);

        await ExecuteDbContextAsync(async db =>
        {
            var balance = await db.LeaveBalances.AsNoTracking()
                                  .FirstAsync(lb
                                      => lb.EmployeeId == DefaultEmployeeId && lb.LeaveType == LeaveType.Earned);
            balance.Balance.ShouldBe(3m);

            var ledger = await db.LeaveTransactions.AsNoTracking()
                                 .FirstOrDefaultAsync(lt =>
                                     lt.EmployeeId == DefaultEmployeeId &&
                                     lt.LeaveType == LeaveType.Earned &&
                                     lt.Type == LeaveTransactionType.Debit);
            ledger.ShouldNotBeNull();
            ledger.Change.ShouldBe(-7m); // delta difference (3 - 10)
            ledger.Note.ShouldBe("Manual correction");
        });
    }

    [Fact]
    public async Task SetBalance_IdentityForbidden_IfNoLeavesManagePermission()
    {
        var req = new SetBalanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            LeaveType = LeaveType.Sick,
            Days = 5m
        };

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); // Remove LeavesManage claim
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });

        var (rsp, _) = await client.POSTAsync<SetBalanceEndpoint, SetBalanceRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task SetBalance_ValidationFailure_ForZeroAdjustment()
    {
        var req = new SetBalanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            LeaveType = LeaveType.Sick,
            Days = 0m
        };

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.POSTAsync<SetBalanceEndpoint, SetBalanceRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task SetBalance_Conflict_WhenAdjustmentMakesAvailableBalanceNegative()
    {
        var req = new SetBalanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            LeaveType = LeaveType.Sick,
            Days = -1m
        };

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.POSTAsync<SetBalanceEndpoint, SetBalanceRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }
}