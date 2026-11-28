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

public class BatchApproveFbpDeclarationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task BatchApproveFbpDeclaration_MixedScenarios_ReturnsPartialSuccess()
    {
        var submittedId = Guid.Empty;
        var submittedToken = string.Empty;

        var draftId = Guid.Empty;
        var draftToken = string.Empty;

        var tokenMismatchId = Guid.Empty;
        var componentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            FbpTestSalary.Add(db, DefaultOrganizationId, DefaultEmployeeId, new(2024, 4, 1));
            var component = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId,
                DisplayName = "Fuel",
                Status = ComponentStatus.Active,
                IsFbpComponent = true
            };
            db.ReimbursementComponents.Add(component);
            componentId = component.Id;
            await db.SaveChangesAsync();

            var submittedDecl = new EmployeeFbpDeclaration
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"), Status = FbpDeclarationStatus.Submitted,
                TotalFbpPool = 50000m,
                Allocations =
                [
                    new() { ReimbursementComponentId = component.Id, DeclaredAmount = 50000m, ApprovedAmount = 50000m }
                ]
            };

            var draftDecl = new EmployeeFbpDeclaration
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2025-2026"),
                Status = FbpDeclarationStatus.Draft // Invalid state
            };

            var tokenMismatchDecl = new EmployeeFbpDeclaration
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2026-2027"),
                Status = FbpDeclarationStatus.Submitted // Valid state, bad token later
            };

            await db.EmployeeFbpDeclarations.AddRangeAsync(submittedDecl, draftDecl, tokenMismatchDecl);
            await db.SaveChangesAsync();

            submittedId = submittedDecl.Id;
            submittedToken = ConcurrencyTokenHelper.ToHeader(submittedDecl.xmin);
            draftId = draftDecl.Id;
            draftToken = ConcurrencyTokenHelper.ToHeader(draftDecl.xmin);
            tokenMismatchId = tokenMismatchDecl.Id;
        });

        var req = new BatchApproveFbpDeclarationRequest
        {
            Items =
            [
                new()
                {
                    Id = submittedId, IfMatch = submittedToken,
                    Allocations = [new() { ReimbursementComponentId = componentId, ApprovedAmount = 50000.01m }]
                },
                new() { Id = submittedId, IfMatch = submittedToken }, // Success
                new() { Id = draftId, IfMatch = draftToken },         // Conflict
                new() { Id = tokenMismatchId, IfMatch = "\"999\"" }   // Token mismatch
            ]
        };

        var client = CreateIdempotentClient();
        var (rsp, res) =
            await client
                .POSTAsync<BatchApproveFbpDeclarationEndpoint, BatchApproveFbpDeclarationRequest,
                    BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(4);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(3);

        res.Successful.First().Id.ShouldBe(submittedId);

        res.Failed.First(f => f.Index == 0).Status.ShouldBe(400);
        res.Failed.First(f => f.Index == 2).Status.ShouldBe(409); // Draft conflict
        res.Failed.First(f => f.Index == 3).Status
           .ShouldBe(412); // Token mismatch (Valid format, but fails DB concurrency check)

        // Verify ReimbursementBalance was created
        var balance = await ExecuteDbContextAsync(async db =>
                          await db.ReimbursementBalances.FirstOrDefaultAsync(b =>
                              b.EmployeeId == DefaultEmployeeId &&
                              b.FiscalPeriod.StartDate == new DateOnly(2024, 4, 1) &&
                              b.FiscalPeriod.EndDate == new DateOnly(2025, 3, 31)));

        balance.ShouldNotBeNull();
        balance.TotalAllotted.ShouldBe(50000m);
    }
}