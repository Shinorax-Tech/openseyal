using System.Net;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.ReimbursementClaims;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.ReimbursementClaims;

public class GetReimbursementClaimTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(CurrencyCode.INR), InlineData(CurrencyCode.USD), InlineData(null)]
    public async Task GetClaim_AsOwner_ReturnsOk(CurrencyCode? currency)
    {
        var claimId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var branch = await db.Branches.SingleAsync(b => b.Id == DefaultBranchId);
            branch.Currency = currency;
            var component = new ReimbursementComponent
                { OrganizationId = DefaultOrganizationId, DisplayName = "Travel", Status = ComponentStatus.Active };
            db.ReimbursementComponents.Add(component);

            var claim = new ReimbursementClaim
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                ReimbursementComponentId = component.Id,
                ClaimNumber = "RC-GET1", ClaimDate = new(2025, 1, 1), ClaimedAmount = 5000m,
                Status = RequestStatus.Pending
            };
            db.ReimbursementClaims.Add(claim);
            await db.SaveChangesAsync();

            claimId = claim.Id;
        });

        var client = CreateClient();
        var req = new GetReimbursementClaimRequest { Id = claimId };

        var (rsp, res) =
            await client
                .GETAsync<GetReimbursementClaimEndpoint, GetReimbursementClaimRequest, ReimbursementClaimResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Currency.ShouldBe(currency ?? CurrencyCode.XXX);
        res.Id.ShouldBe(claimId);
        res.EmployeeId.ShouldBe(DefaultEmployeeId);
        res.ClaimedAmount.ShouldBe(5000m);

        var (listRsp, list) =
            await client
                .GETAsync<GetReimbursementClaimsEndpoint, GetReimbursementClaimsRequest,
                    Paging<ReimbursementClaimResponse>>(new() { Filter = $"Id={claimId}" });
        listRsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        list.Count.ShouldBe(1);
        list.Data.Single().Currency.ShouldBe(currency ?? CurrencyCode.XXX);
    }

    [Fact]
    public async Task GetClaim_AsNonOwnerWithoutPermission_ReturnsNotFound()
    {
        var claimId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            // Seed a totally different user/employee and assign the claim to THEM
            var otherUserId = Guid.NewGuid();
            var otherEmployeeId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = otherUserId, ClerkId = Guid.NewGuid().ToString(), Email = $"other_{Guid.NewGuid():N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });
            db.Employees.Add(
                new()
                {
                    Id = otherEmployeeId,
                    UserId = otherUserId,
                    OrganizationId = DefaultOrganizationId,
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                        }
                    ]
                });

            var component = new ReimbursementComponent
                { OrganizationId = DefaultOrganizationId, DisplayName = "Travel", Status = ComponentStatus.Active };
            db.ReimbursementComponents.Add(component);

            var claim = new ReimbursementClaim
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = otherEmployeeId,
                ReimbursementComponentId = component.Id,
                ClaimNumber = "RC-GET2", ClaimDate = new(2025, 1, 1), ClaimedAmount = 5000m,
                Status = RequestStatus.Pending
            };
            db.ReimbursementClaims.Add(claim);
            await db.SaveChangesAsync();

            claimId = claim.Id;
        });

        // Use a client that drops the PayrollRead permission, so they act as a regular employee
        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); });

        var req = new GetReimbursementClaimRequest { Id = claimId };
        var (rsp, _) =
            await client
                .GETAsync<GetReimbursementClaimEndpoint, GetReimbursementClaimRequest, ReimbursementClaimResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}