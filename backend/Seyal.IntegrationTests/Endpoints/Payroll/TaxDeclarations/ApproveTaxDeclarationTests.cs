using System.Net;
using FastEndpoints;
using Seyal.Domain.Common;
using Seyal.Domain.Entities.Investments;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.TaxDeclarations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.TaxDeclarations;

public class ApproveTaxDeclarationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task Approve_ValidDeclaration_UpdatesStatusAndOverridesAmount()
    {
        var declarationId = Guid.Empty;
        var item1Id = Guid.Empty;
        var item2Id = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var declaration = new InvestmentDeclaration
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"), TaxRegime = TaxRegime.India_Old_2026,
                Status = InvestmentDeclarationStatus.Submitted, SubmittedOn = DateTime.UtcNow,
                Items =
                [
                    new()
                    {
                        SectionCategory = SectionCategory.Section80C, InvestmentType = InvestmentType.Lic,
                        DeclaredAmount = 50000m
                    },
                    new()
                    {
                        SectionCategory = SectionCategory.Section80D, InvestmentType = InvestmentType.MediclaimSelf,
                        DeclaredAmount = 25000m
                    }
                ]
            };
            db.InvestmentDeclarations.Add(declaration);
            await db.SaveChangesAsync();

            declarationId = declaration.Id;
            item1Id = declaration.Items.First().Id;
            item2Id = declaration.Items.Last().Id;
            token = ConcurrencyTokenHelper.ToHeader(declaration.xmin);
        });

        var req = new ApproveTaxDeclarationRequest
        {
            Id = declarationId, IfMatch = token,
            Items =
            [
                new() { ItemId = item1Id, ApprovedAmount = 45000m } // Override item 1
            ]
        };
        var client = await CreateApproverClientAsync(token);

        var (rsp, _) =
            await client.POSTAsync<ApproveTaxDeclarationEndpoint, ApproveTaxDeclarationRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var updated = await FindEntityAsync<InvestmentDeclaration>(declarationId);
        updated.ShouldNotBeNull();
        updated.Status.ShouldBe(InvestmentDeclarationStatus.Reviewed);

        var updatedItem1 = await FindEntityAsync<InvestmentDeclarationItem>(item1Id);
        updatedItem1!.ApprovedAmount.ShouldBe(45000m); // Picked up override

        var updatedItem2 = await FindEntityAsync<InvestmentDeclarationItem>(item2Id);
        updatedItem2!.ApprovedAmount.ShouldBe(25000m); // Defaulted to DeclaredAmount
    }

    [Fact]
    public async Task Approve_NonSubmittedDeclaration_ReturnsConflict()
    {
        var declarationId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var declaration = new InvestmentDeclaration
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"), TaxRegime = TaxRegime.India_Old_2026,
                Status = InvestmentDeclarationStatus.Reviewed, // Already reviewed
                SubmittedOn = DateTime.UtcNow
            };
            db.InvestmentDeclarations.Add(declaration);
            await db.SaveChangesAsync();

            declarationId = declaration.Id;
            token = ConcurrencyTokenHelper.ToHeader(declaration.xmin);
        });

        var req = new ApproveTaxDeclarationRequest { Id = declarationId, IfMatch = token, Items = [] };
        var client = await CreateApproverClientAsync(token);

        var (rsp, _) =
            await client.POSTAsync<ApproveTaxDeclarationEndpoint, ApproveTaxDeclarationRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }
}