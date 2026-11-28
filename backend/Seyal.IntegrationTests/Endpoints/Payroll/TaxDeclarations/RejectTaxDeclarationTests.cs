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

public class RejectTaxDeclarationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task Reject_ValidDeclaration_RequiresReasonAndMakesItVisibleToEmployee()
    {
        var declarationId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var declaration = new InvestmentDeclaration
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"),
                Status = InvestmentDeclarationStatus.Submitted
            };
            db.InvestmentDeclarations.Add(declaration);
            await db.SaveChangesAsync();

            declarationId = declaration.Id;
            token = ConcurrencyTokenHelper.ToHeader(declaration.xmin);
        });

        var req = new RejectTaxDeclarationRequest
            { Id = declarationId, IfMatch = token, Reason = "  Update the proof.  " };
        var (missing, _) = await CreateIdempotentClient(token)
                               .POSTAsync<RejectTaxDeclarationEndpoint, RejectTaxDeclarationRequest, EmptyResponse>(
                                   new() { Id = declarationId, IfMatch = token, Reason = " " });
        missing.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var (rsp, response) = await CreateIdempotentClient(token)
                                  .POSTAsync<RejectTaxDeclarationEndpoint, RejectTaxDeclarationRequest,
                                      TaxDeclarationResponse>(req);
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.ReturnReason.ShouldBe("Update the proof.");

        var employeeClient = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"));
        var (read, detail) = await employeeClient
                                 .GETAsync<GetTaxDeclarationEndpoint, GetTaxDeclarationRequest, TaxDeclarationResponse>(
                                     new() { Id = declarationId });
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        detail.ReturnReason.ShouldBe(response.ReturnReason);

        var (resubmitted, _) = await CreateIdempotentClient(detail.ConcurrencyToken)
                                   .PATCHAsync<UpdateMyTaxDeclarationEndpoint, UpdateMyTaxDeclarationRequest,
                                       TaxDeclarationResponse>(
                                       new() { Id = declarationId, TaxRegime = detail.TaxRegime });
        resubmitted.StatusCode.ShouldBe(HttpStatusCode.OK);

        var rejected = await FindEntityAsync<InvestmentDeclaration>(declarationId);
        rejected.ShouldNotBeNull();
        rejected.Status.ShouldBe(InvestmentDeclarationStatus.Submitted);
        rejected.ReturnReason.ShouldBeNull();
    }

    [Fact]
    public async Task Reject_PendingDeclaration_ReturnsConflict()
    {
        var declarationId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var declaration = new InvestmentDeclaration
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"),
                Status = InvestmentDeclarationStatus.YetToBeConfirmed // Already rejected/pending clarification
            };
            db.InvestmentDeclarations.Add(declaration);
            await db.SaveChangesAsync();

            declarationId = declaration.Id;
            token = ConcurrencyTokenHelper.ToHeader(declaration.xmin);
        });

        var req = new RejectTaxDeclarationRequest { Id = declarationId, IfMatch = token, Reason = "Update the proof." };
        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client.POSTAsync<RejectTaxDeclarationEndpoint, RejectTaxDeclarationRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Cannot reject");
    }
}