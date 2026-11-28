using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.ReimbursementClaims;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.ReimbursementClaims;

public class GetMyReimbursementClaimsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetMyClaims_ReturnsOnlyAuthenticatedUsersClaims()
    {
        var otherEmployeeId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
                { OrganizationId = DefaultOrganizationId, DisplayName = "Food", Status = ComponentStatus.Active };
            db.ReimbursementComponents.Add(component);

            // Add other employee
            var otherUser = new User
            {
                Id = Guid.NewGuid(), ClerkId = Guid.NewGuid().ToString(), Email = $"other_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(otherUser);
            db.Employees.Add(
                new()
                {
                    Id = otherEmployeeId,
                    UserId = otherUser.Id,
                    OrganizationId = DefaultOrganizationId,
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                        }
                    ]
                });

            // My Claims (2)
            db.ReimbursementClaims.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, ClaimDate = new(2025, 1, 1), EmployeeId = DefaultEmployeeId,
                    ReimbursementComponentId = component.Id,
                    ClaimedAmount = 100m, ClaimNumber = "RC-M1"
                });
            db.ReimbursementClaims.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, ClaimDate = new(2025, 1, 1), EmployeeId = DefaultEmployeeId,
                    ReimbursementComponentId = component.Id,
                    ClaimedAmount = 200m, ClaimNumber = "RC-M2"
                });

            // Other Claim (1)
            db.ReimbursementClaims.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, ClaimDate = new(2025, 1, 1), EmployeeId = otherEmployeeId,
                    ReimbursementComponentId = component.Id,
                    ClaimedAmount = 300m, ClaimNumber = "RC-O1"
                });

            await db.SaveChangesAsync();
        });

        var req = new GetMyReimbursementClaimsRequest();
        var client = CreateClient();

        var (rsp, res) =
            await client
                .GETAsync<GetMyReimbursementClaimsEndpoint, GetMyReimbursementClaimsRequest,
                    Paging<ReimbursementClaimResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(2); // Only my claims
        res.Data.ShouldAllBe(c => c.EmployeeId == DefaultEmployeeId);
    }
}