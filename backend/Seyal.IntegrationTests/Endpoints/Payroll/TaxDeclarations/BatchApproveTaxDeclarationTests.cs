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

public class BatchApproveTaxDeclarationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task BatchApprove_MixedScenarios_ReturnsMultiStatus207()
    {
        var validId = Guid.Empty;
        var conflictId = Guid.Empty;
        var invalidTokenId = Guid.Empty;

        var validToken = string.Empty;
        var conflictToken = string.Empty;
        var invalidToken = "\"999\""; // Force concurrency error

        await ExecuteDbContextAsync(async db =>
        {
            var decl1 = new InvestmentDeclaration
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"),
                Status = InvestmentDeclarationStatus.Submitted
            };
            var decl2 = new InvestmentDeclaration
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2025-2026"),
                Status = InvestmentDeclarationStatus.Reviewed
            }; // Conflict
            var decl3 = new InvestmentDeclaration
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2026-2027"),
                Status = InvestmentDeclarationStatus.Submitted
            }; // Concurrency token mismatch

            await db.InvestmentDeclarations.AddRangeAsync(decl1, decl2, decl3);
            await db.SaveChangesAsync();

            validId = decl1.Id;
            validToken = ConcurrencyTokenHelper.ToHeader(decl1.xmin);
            conflictId = decl2.Id;
            conflictToken = ConcurrencyTokenHelper.ToHeader(decl2.xmin);
            invalidTokenId = decl3.Id;
        });

        var req = new BatchApproveTaxDeclarationRequest
        {
            Items =
            [
                new() { Id = validId, IfMatch = validToken },
                new() { Id = conflictId, IfMatch = conflictToken },
                new() { Id = invalidTokenId, IfMatch = invalidToken }
            ]
        };

        var client = await CreateApproverClientAsync();
        var (rsp, res) =
            await client
                .POSTAsync<BatchApproveTaxDeclarationEndpoint, BatchApproveTaxDeclarationRequest,
                    BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(3);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(2);

        res.Successful.First().Id.ShouldBe(validId);

        res.Failed.First(f => f.Index == 1).Status.ShouldBe(409); // Conflict: Already reviewed
        res.Failed.First(f => f.Index == 2).Status.ShouldBe(412); // Precondition failed: Concurrency error
    }
}