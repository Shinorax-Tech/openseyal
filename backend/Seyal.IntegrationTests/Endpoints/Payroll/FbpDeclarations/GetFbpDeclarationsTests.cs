using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Common;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.FbpDeclarations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.FbpDeclarations;

public class GetFbpDeclarationsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetFbpDeclarations_FilteringViaGridify_Succeeds()
    {
        await ExecuteDbContextAsync(async db =>
        {
            await db.EmployeeFbpDeclarations.AddRangeAsync(
                new EmployeeFbpDeclaration
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"),
                    Status = FbpDeclarationStatus.Submitted
                },
                new EmployeeFbpDeclaration
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2025-2026"),
                    Status = FbpDeclarationStatus.Approved
                });
            await db.SaveChangesAsync();
        });

        var req = new GetFbpDeclarationsRequest { Filter = "status=Approved" };
        var client = CreateClient();
        var (rsp, res) =
            await client
                .GETAsync<GetFbpDeclarationsEndpoint, GetFbpDeclarationsRequest, Paging<FbpDeclarationResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);
        res.Data.First().FiscalYear.ShouldBe("2025-2026");
    }
}