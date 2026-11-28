using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Common;
using Seyal.Domain.Entities.Investments;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.TaxDeclarations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.TaxDeclarations;

public class UpdateMyTaxDeclarationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task Update_PendingDeclaration_WipesAndReplacesItemsSuccessfully()
    {
        var declarationId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var declaration = new InvestmentDeclaration
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"), TaxRegime = TaxRegime.India_Old_2026,
                Status = InvestmentDeclarationStatus.YetToBeConfirmed, // Modifiable state
                Items =
                [
                    new()
                    {
                        SectionCategory = SectionCategory.Section80C,
                        InvestmentType = InvestmentType.Lic,
                        DeclaredAmount = 50000m,
                        AdditionalDetails = new()
                        {
                            ["InsurerName"] = "Life Insurance Corporation",
                            ["PolicyNumber"] = "LIC987654321"
                        }
                    }
                ]
            };
            db.InvestmentDeclarations.Add(declaration);
            await db.SaveChangesAsync();

            // Fetch a completely fresh, untracked copy to securely grab the generated xmin
            var freshDeclaration =
                await db.InvestmentDeclarations.AsNoTracking().FirstAsync(d => d.Id == declaration.Id);
            declarationId = freshDeclaration.Id;
            token = ConcurrencyTokenHelper.ToHeader(freshDeclaration.xmin);
        });

        var req = new UpdateMyTaxDeclarationRequest
        {
            Id = declarationId, IfMatch = token, TaxRegime = TaxRegime.India_New_2026,
            Items =
            [
                new()
                {
                    InvestmentType = InvestmentType.MediclaimSelf,
                    DeclaredAmount = 25000m,
                    AdditionalDetails = new()
                    {
                        ["InsurerName"] = "HDFC Ergo",
                        ["PolicyNumber"] = "MED123456"
                    }
                },
                new()
                {
                    InvestmentType = InvestmentType.MediclaimSelfSenior,
                    DeclaredAmount = 50000m,
                    AdditionalDetails = new()
                    {
                        ["InsurerName"] = "Star Health Insurance",
                        ["PolicyNumber"] = "MED654321"
                    }
                }
            ]
        };

        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client.PATCHAsync<UpdateMyTaxDeclarationEndpoint, UpdateMyTaxDeclarationRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var updated = await ExecuteDbContextAsync(async db =>
        {
            return await db.InvestmentDeclarations
                           .Include(d => d.Items)
                           .FirstOrDefaultAsync(d => d.Id == declarationId);
        });

        updated.ShouldNotBeNull();
        updated.Status.ShouldBe(InvestmentDeclarationStatus.Submitted); // Automatically reverted to Submitted on edit
        updated.TaxRegime.ShouldBe(TaxRegime.India_New_2026);

        updated.Items.Count.ShouldBe(2);
        updated.Items.ShouldAllBe(i => i.SectionCategory == SectionCategory.Section80D);
        updated.Items.ShouldAllBe(i => i.ApprovedAmount == 0m); // Reset to 0 on edit
    }

    [Fact]
    public async Task Update_SubmittedDeclaration_ReturnsConflict()
    {
        var declarationId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var declaration = new InvestmentDeclaration
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"), TaxRegime = TaxRegime.India_Old_2026,
                Status = InvestmentDeclarationStatus.Submitted, // Cannot be edited while locked in review
                Items = []
            };
            db.InvestmentDeclarations.Add(declaration);
            await db.SaveChangesAsync();

            var freshDeclaration =
                await db.InvestmentDeclarations.AsNoTracking().FirstAsync(d => d.Id == declaration.Id);
            declarationId = freshDeclaration.Id;
            token = ConcurrencyTokenHelper.ToHeader(freshDeclaration.xmin);
        });

        var req = new UpdateMyTaxDeclarationRequest
            { Id = declarationId, IfMatch = token, TaxRegime = TaxRegime.India_New_2026, Items = [] };

        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client.PATCHAsync<UpdateMyTaxDeclarationEndpoint, UpdateMyTaxDeclarationRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Cannot modify");
    }
}