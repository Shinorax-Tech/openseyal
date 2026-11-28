using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Common;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.ReimbursementClaims;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.ReimbursementClaims;

public class DeleteMyReimbursementClaimTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task Delete_PendingClaim_DeletesSuccessfully()
    {
        var claimId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
                { OrganizationId = DefaultOrganizationId, DisplayName = "Food", Status = ComponentStatus.Active };
            db.ReimbursementComponents.Add(component);

            var claim = new ReimbursementClaim
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                ReimbursementComponentId = component.Id,
                ClaimNumber = "RC-DEL1", ClaimDate = new(2025, 1, 1), ClaimedAmount = 1000m,
                Status = RequestStatus.Pending
            };
            db.ReimbursementClaims.Add(claim);
            await db.SaveChangesAsync();

            claimId = claim.Id;
        });

        var req = new DeleteMyReimbursementClaimRequest { Id = claimId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<ReimbursementClaim>(claimId));

        var (rsp, _) =
            await client
                .DELETEAsync<DeleteMyReimbursementClaimEndpoint, DeleteMyReimbursementClaimRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var deleted = await FindEntityAsync<ReimbursementClaim>(claimId);
        deleted.ShouldBeNull();
    }

    [Fact]
    public async Task Delete_ApprovedClaim_ReturnsConflict_AndPreservesClaimAndBalance()
    {
        var claimId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
                { OrganizationId = DefaultOrganizationId, DisplayName = "Food", Status = ComponentStatus.Active };
            db.ReimbursementComponents.Add(component);

            var claim = new ReimbursementClaim
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                ReimbursementComponentId = component.Id,
                ClaimNumber = "RC-DEL2", ClaimDate = new(2025, 1, 1), ClaimedAmount = 1000m,
                ApprovedAmount = 1000m, Status = RequestStatus.Approved
            };
            db.ReimbursementClaims.Add(claim);

            db.ReimbursementBalances.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    ReimbursementComponentId = component.Id,
                    FiscalPeriod = FiscalPeriod.FromMonth(2025, 1), TotalAllotted = 5000m, ClaimedSoFar = 1000m
                });
            await db.SaveChangesAsync();

            claimId = claim.Id;
        });

        var req = new DeleteMyReimbursementClaimRequest { Id = claimId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<ReimbursementClaim>(claimId));

        var (rsp, _) =
            await client
                .DELETEAsync<DeleteMyReimbursementClaimEndpoint, DeleteMyReimbursementClaimRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var balance = await ExecuteDbContextAsync(async db =>
                          await db.ReimbursementBalances.AsNoTracking()
                                  .FirstOrDefaultAsync(b => b.EmployeeId == DefaultEmployeeId));
        balance.ShouldNotBeNull();
        balance.ClaimedSoFar.ShouldBe(1000m);

        var claim = await FindEntityAsync<ReimbursementClaim>(claimId);
        claim.ShouldNotBeNull();
        claim.Status.ShouldBe(RequestStatus.Approved);
    }
}