using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Common;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.FbpDeclarations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.FbpDeclarations;

public class RejectFbpDeclarationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task RejectFbpDeclaration_Valid_RejectsSuccessfully()
    {
        var declarationId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var declaration = new EmployeeFbpDeclaration
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"), Status = FbpDeclarationStatus.Submitted
            };
            db.EmployeeFbpDeclarations.Add(declaration);
            await db.SaveChangesAsync();

            declarationId = declaration.Id;
            token = ConcurrencyTokenHelper.ToHeader(declaration.xmin);
        });

        var req = new RejectFbpDeclarationRequest { Id = declarationId, IfMatch = token };
        var client = CreateIdempotentClient(token);

        foreach (var invalidReason in new[] { "", "   ", new string('x', 2001) })
        {
            req.Reason = invalidReason;
            var (bad, _) =
                await client.POSTAsync<RejectFbpDeclarationEndpoint, RejectFbpDeclarationRequest, EmptyResponse>(req);
            bad.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            ScopedRecordTestData.NewKey(client);
        }

        req.Reason = "  Correct the allocation.  ";
        var (rsp, response) =
            await client.POSTAsync<RejectFbpDeclarationEndpoint, RejectFbpDeclarationRequest, FbpDeclarationResponse>(
                req);
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.RejectionReason.ShouldBe("Correct the allocation.");

        var rejected = await FindEntityAsync<EmployeeFbpDeclaration>(declarationId);
        rejected.ShouldNotBeNull();
        rejected.Status.ShouldBe(FbpDeclarationStatus.Rejected);
        rejected.RejectionReason.ShouldBe("Correct the allocation.");
    }

    [Theory, InlineData(FbpDeclarationStatus.Draft), InlineData(FbpDeclarationStatus.Approved),
     InlineData(FbpDeclarationStatus.Rejected)]
    public async Task RejectFbpDeclaration_NonSubmittedStatus_ReturnsConflict(FbpDeclarationStatus status)
    {
        var declarationId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var declaration = new EmployeeFbpDeclaration
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"),
                Status = status
            };
            db.EmployeeFbpDeclarations.Add(declaration);

            if (status == FbpDeclarationStatus.Approved)
            {
                db.ReimbursementBalances.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId,
                        EmployeeId = DefaultEmployeeId,
                        FiscalPeriod = declaration.FiscalPeriod,
                        ReimbursementComponent = new() { OrganizationId = DefaultOrganizationId, DisplayName = "Fuel" },
                        TotalAllotted = 100m,
                        ClaimedSoFar = 25m,
                        PendingAmount = 25m
                    });
            }
            await db.SaveChangesAsync();

            declarationId = declaration.Id;
            token = ConcurrencyTokenHelper.ToHeader(declaration.xmin);
        });

        var req = new RejectFbpDeclarationRequest { Id = declarationId, IfMatch = token, Reason = "Review requested." };
        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client.POSTAsync<RejectFbpDeclarationEndpoint, RejectFbpDeclarationRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var declarationAfterReject = await FindEntityAsync<EmployeeFbpDeclaration>(declarationId);
        declarationAfterReject!.Status.ShouldBe(status);

        if (status == FbpDeclarationStatus.Approved)
        {
            var balance = await ExecuteDbContextAsync(db => db.ReimbursementBalances.SingleAsync());
            balance.TotalAllotted.ShouldBe(100m);
            balance.ClaimedSoFar.ShouldBe(25m);
            balance.PendingAmount.ShouldBe(25m);
        }
    }
}