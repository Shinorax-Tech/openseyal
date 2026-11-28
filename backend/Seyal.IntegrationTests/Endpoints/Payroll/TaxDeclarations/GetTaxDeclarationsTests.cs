using System.Net;
using System.Text.Json;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Common;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Investments;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.TaxDeclarations;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.TaxDeclarations;

public class GetTaxDeclarationsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(false, true), InlineData(true, true), InlineData(true, false)]
    public async Task GetDeclarations_WithGridifyFilter_RespectsApprovalScope(bool approverOnly, bool inScope)
    {
        await ExecuteDbContextAsync(async db =>
        {
            await db.InvestmentDeclarations.AddRangeAsync(
                new InvestmentDeclaration
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"),
                    Status = InvestmentDeclarationStatus.Submitted
                },
                new InvestmentDeclaration
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2025-2026"),
                    Status = InvestmentDeclarationStatus.Reviewed
                },
                new InvestmentDeclaration
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2026-2027"),
                    Status = InvestmentDeclarationStatus.Reviewed
                });
            await db.SaveChangesAsync();
        });

        var req = new GetTaxDeclarationsRequest { Filter = "status=Reviewed" };
        var client = CreateClient(c =>
        {
            if (!approverOnly)
                return;

            c.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.TaxDeclarationsApprove);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[]
                    {
                        new PermissionScopeClaim(
                            AppPermissions.TaxDeclarationsApprove,
                            false,
                            [inScope ? DefaultBranchId : Guid.NewGuid()])
                    }));
        });

        var (rsp, res) =
            await client
                .GETAsync<GetTaxDeclarationsEndpoint, GetTaxDeclarationsRequest, Paging<TaxDeclarationResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(inScope ? 2 : 0);
        res.Data.ShouldAllBe(d => d.Status == InvestmentDeclarationStatus.Reviewed);
    }
}