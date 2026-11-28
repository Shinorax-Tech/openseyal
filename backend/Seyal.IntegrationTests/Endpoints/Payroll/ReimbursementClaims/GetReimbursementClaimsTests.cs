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

public class GetReimbursementClaimsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(CurrencyCode.INR, false), InlineData(null, false), InlineData(CurrencyCode.INR, true)]
    public async Task GetClaims_WithGridifyFilter_ReturnsFilteredResults(CurrencyCode? currency, bool deletedBranch)
    {
        App.StorageServiceMock.SetupGet(s => s.PublicCdnPrefix).Returns("https://avatars.test/");
        await ExecuteDbContextAsync(async db =>
        {
            var branch = await db.Branches.SingleAsync(b => b.Id == DefaultBranchId);
            branch.Currency = currency;
            db.ProfileImages.Add(
                new()
                {
                    EmployeeId = DefaultEmployeeId, Type = ImageType.Employee,
                    ObjectKey = "public/employees/avatar.png"
                });
            var component = new ReimbursementComponent
                { OrganizationId = DefaultOrganizationId, DisplayName = "Travel", Status = ComponentStatus.Active };
            db.ReimbursementComponents.Add(component);

            await db.ReimbursementClaims.AddRangeAsync(
                new ReimbursementClaim
                {
                    OrganizationId = DefaultOrganizationId, ClaimDate = new(2025, 1, 1), EmployeeId = DefaultEmployeeId,
                    ReimbursementComponentId = component.Id, ClaimNumber = "RC-F1", ClaimedAmount = 100m,
                    Status = RequestStatus.Approved
                },
                new ReimbursementClaim
                {
                    OrganizationId = DefaultOrganizationId, ClaimDate = new(2025, 1, 1), EmployeeId = DefaultEmployeeId,
                    ReimbursementComponentId = component.Id, ClaimNumber = "RC-F2", ClaimedAmount = 200m,
                    Status = RequestStatus.Approved
                },
                new ReimbursementClaim
                {
                    OrganizationId = DefaultOrganizationId, ClaimDate = new(2025, 1, 1), EmployeeId = DefaultEmployeeId,
                    ReimbursementComponentId = component.Id, ClaimNumber = "RC-F3", ClaimedAmount = 300m,
                    Status = RequestStatus.Pending
                });
            await db.SaveChangesAsync();
        });

        if (deletedBranch)
        {
            await ExecuteDbContextAsync(async db =>
            {
                var branch = await db.Branches.SingleAsync(b => b.Id == DefaultBranchId);
                branch.DeletedAt = branch.CreatedAt;
                await db.SaveChangesAsync();
            });
        }

        var req = new GetReimbursementClaimsRequest { Filter = "status=Approved" };
        var client = CreateClient();

        var (rsp, res) =
            await client
                .GETAsync<GetReimbursementClaimsEndpoint, GetReimbursementClaimsRequest,
                    Paging<ReimbursementClaimResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.ShouldAllBe(c => c.Currency == (deletedBranch ? CurrencyCode.XXX : currency ?? CurrencyCode.XXX));
        res.Data.Count().ShouldBe(2); // Only the 2 approved claims
        res.Data.ShouldAllBe(c => c.Status == RequestStatus.Approved);
        res.Data.ShouldAllBe(c => c.EmployeeProfileImageUrl == "https://avatars.test/public/employees/avatar.png");
    }
}