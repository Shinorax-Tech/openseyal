using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Approvals;
using Seyal.Features.Payroll.ReimbursementClaims;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.ReimbursementClaims;

public class DeleteMyReimbursementClaimHardeningTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task DeletionReleasesReservationAndStaleDeletionRollsBack()
    {
        var request = await SubmitAsync(ApprovalRequestType.ReimbursementClaim);
        var (stale, _) = await CreateIdempotentClient()
                             .DELETEAsync<DeleteMyReimbursementClaimEndpoint, DeleteMyReimbursementClaimRequest,
                                 EmptyResponse>(
                                 new()
                                 {
                                     Id = request.Id,
                                     IfMatch = "\"1\""
                                 });
        stale.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        await ExecuteDbContextAsync(async db => (await db.ReimbursementBalances.AsNoTracking()
                                                         .SingleAsync()).PendingAmount.ShouldBe(100));
        var (deleted, _) = await CreateIdempotentClient()
                               .DELETEAsync<DeleteMyReimbursementClaimEndpoint, DeleteMyReimbursementClaimRequest,
                                   EmptyResponse>(
                                   new()
                                   {
                                       Id = request.Id,
                                       IfMatch = $"\"{request.Token}\""
                                   });
        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent, await deleted.Content.ReadAsStringAsync());
        await ExecuteDbContextAsync(async db =>
        {
            (await db.ReimbursementBalances.AsNoTracking()
                     .SingleAsync()).PendingAmount.ShouldBe(0);
            (await db.ApprovalRounds.AsNoTracking()
                     .SingleAsync()).Status.ShouldBe(ApprovalRoundStatus.Cancelled);
        });
    }
}