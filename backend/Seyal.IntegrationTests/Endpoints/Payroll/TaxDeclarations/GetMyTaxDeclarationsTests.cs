using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Common;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.TaxDeclarations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.TaxDeclarations;

public class GetMyTaxDeclarationsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetMyDeclarations_ReturnsOnlyAuthenticatedUsersDeclarations()
    {
        await ExecuteDbContextAsync(async db =>
        {
            // Generate dynamic auxiliary user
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

            // My Declarations
            db.InvestmentDeclarations.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"),
                    Status = InvestmentDeclarationStatus.Submitted
                });
            db.InvestmentDeclarations.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2025-2026"),
                    Status = InvestmentDeclarationStatus.Submitted
                });

            // Other Employee's Declaration
            db.InvestmentDeclarations.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = otherEmployeeId,
                    FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"),
                    Status = InvestmentDeclarationStatus.Submitted
                });

            await db.SaveChangesAsync();
        });

        var req = new GetMyTaxDeclarationsRequest();
        var client = CreateClient();

        var (rsp, res) =
            await client
                .GETAsync<GetMyTaxDeclarationsEndpoint, GetMyTaxDeclarationsRequest,
                    Paging<TaxDeclarationResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(2); // Only mine
        res.Data.ShouldAllBe(d => d.EmployeeId == DefaultEmployeeId);
    }
}