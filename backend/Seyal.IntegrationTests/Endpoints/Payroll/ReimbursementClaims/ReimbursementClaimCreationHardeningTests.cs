using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Features.Payroll.ReimbursementClaims;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.ReimbursementClaims;

public class ReimbursementClaimCreationHardeningTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task ConcurrentSubmissionsCannotOverReserveTheSameMonthlyBalance()
    {
        async Task<HttpStatusCode> SubmitClaimAsync()
        {
            var (http, _) = await CreateIdempotentClient()
                                .POSTAsync<CreateMyReimbursementClaimEndpoint, CreateMyReimbursementClaimRequest,
                                    EmptyResponse>(
                                    new()
                                    {
                                        ReimbursementComponentId = ComponentId,
                                        ClaimDate = Today,
                                        ClaimedAmount = 1000,
                                        Description = "Monthly capacity"
                                    });

            return http.StatusCode;
        }

        var results = await Task.WhenAll(SubmitClaimAsync(), SubmitClaimAsync());
        results.Count(s => s == HttpStatusCode.Created)
               .ShouldBe(1);
        results.Count(s => s == HttpStatusCode.Conflict)
               .ShouldBe(1);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.ReimbursementClaims.CountAsync()).ShouldBe(1);
            var balance = await db.ReimbursementBalances.AsNoTracking()
                                  .SingleAsync();
            balance.PendingAmount.ShouldBe(1000);
            balance.AvailableBalance.ShouldBe(0);
        });
    }

    [Fact]
    public async Task FbpSubmissionRequiresAnApprovedAllocationBeforeReview()
    {
        await ExecuteDbContextAsync(async db =>
        {
            (await db.ReimbursementComponents.SingleAsync(c => c.Id == ComponentId)).IsFbpComponent = true;
            await db.SaveChangesAsync();
        });
        var (http, _) = await CreateIdempotentClient()
                            .POSTAsync<CreateMyReimbursementClaimEndpoint, CreateMyReimbursementClaimRequest,
                                EmptyResponse>(
                                new()
                                {
                                    ReimbursementComponentId = ComponentId,
                                    ClaimDate = Today,
                                    ClaimedAmount = 100,
                                    Description = "FBP"
                                });
        http.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.ReimbursementClaims.CountAsync()).ShouldBe(0);
            (await db.ApprovalRounds.CountAsync()).ShouldBe(0);
        });
    }
}