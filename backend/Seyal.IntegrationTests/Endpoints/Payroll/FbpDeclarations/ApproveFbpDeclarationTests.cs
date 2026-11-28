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

public class ApproveFbpDeclarationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task ApproveFbpDeclaration_Valid_OverridesAppliedCorrectly()
    {
        var declarationId = Guid.Empty;
        var compA = Guid.NewGuid();
        var compB = Guid.NewGuid();
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            FbpTestSalary.Add(db, DefaultOrganizationId, DefaultEmployeeId, new(2024, 4, 1));
            var rca = new ReimbursementComponent
            {
                Id = compA, OrganizationId = DefaultOrganizationId, DisplayName = "A",
                ReimbursementType = ReimbursementType.Custom
            };
            var rcb = new ReimbursementComponent
            {
                Id = compB, OrganizationId = DefaultOrganizationId, DisplayName = "B",
                ReimbursementType = ReimbursementType.Custom
            };
            db.ReimbursementComponents.AddRange(rca, rcb);

            var declaration = new EmployeeFbpDeclaration
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"), TotalFbpPool = 100000m,
                Status = FbpDeclarationStatus.Submitted,
                Allocations =
                [
                    new() { ReimbursementComponentId = compA, DeclaredAmount = 50000m },
                    new() { ReimbursementComponentId = compB, DeclaredAmount = 30000m }
                ]
            };
            db.EmployeeFbpDeclarations.Add(declaration);
            await db.SaveChangesAsync();

            declarationId = declaration.Id;
            token = ConcurrencyTokenHelper.ToHeader(declaration.xmin);
        });

        var req = new ApproveFbpDeclarationRequest
        {
            Id = declarationId, IfMatch = token,
            Allocations =
            [
                new() { ReimbursementComponentId = compA, ApprovedAmount = 45000m } // Overridden
            ]
        };

        var client = CreateIdempotentClient(token);
        var validOverrides = req.Allocations;
        List<FbpAllocationOverrideDto>[] invalidOverrides =
        [
            [new() { ReimbursementComponentId = compA, ApprovedAmount = -0.01m }],
            [new() { ReimbursementComponentId = compA, ApprovedAmount = 50000.01m }],
            [new() { ReimbursementComponentId = compA, ApprovedAmount = 0.001m }],
            [new() { ReimbursementComponentId = Guid.NewGuid(), ApprovedAmount = 0m }],
            [new() { ReimbursementComponentId = compA }, new() { ReimbursementComponentId = compA }]
        ];

        foreach (var overrides in invalidOverrides)
        {
            req.Allocations = overrides;
            var (bad, _) =
                await client.POSTAsync<ApproveFbpDeclarationEndpoint, ApproveFbpDeclarationRequest, EmptyResponse>(req);
            bad.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            ScopedRecordTestData.NewKey(client);
        }
        var balanceExists = await ExecuteDbContextAsync(db => db.ReimbursementBalances.AnyAsync());
        balanceExists.ShouldBeFalse();
        req.Allocations = validOverrides;

        var (rsp, _) =
            await client.POSTAsync<ApproveFbpDeclarationEndpoint, ApproveFbpDeclarationRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var updated = await FindEntityAsync<EmployeeFbpDeclaration>(declarationId);
        updated.ShouldNotBeNull();
        updated.Status.ShouldBe(FbpDeclarationStatus.Approved);

        var a = updated.Allocations.First(x => x.ReimbursementComponentId == compA);
        a.ApprovedAmount.ShouldBe(45000m); // Picks up override

        var b = updated.Allocations.First(x => x.ReimbursementComponentId == compB);
        b.ApprovedAmount.ShouldBe(30000m); // Defaults to declared

        var balances = await ExecuteDbContextAsync(async db =>
                           await db.ReimbursementBalances
                                   .Where(b => b.EmployeeId == DefaultEmployeeId &&
                                               b.FiscalPeriod.StartDate == new DateOnly(2024, 4, 1) &&
                                               b.FiscalPeriod.EndDate == new DateOnly(2025, 3, 31)).ToListAsync());
        balances.Count.ShouldBe(2);

        var balA = balances.First(x => x.ReimbursementComponentId == compA);
        balA.TotalAllotted.ShouldBe(45000m);
        balA.ClaimedSoFar.ShouldBe(0m);

        var balB = balances.First(x => x.ReimbursementComponentId == compB);
        balB.TotalAllotted.ShouldBe(30000m);
        balB.ClaimedSoFar.ShouldBe(0m);
    }

    [Fact]
    public async Task ApproveFbpDeclaration_NonSubmittedStatus_ReturnsConflict()
    {
        var declarationId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var declaration = new EmployeeFbpDeclaration
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"), TotalFbpPool = 100000m,
                Status = FbpDeclarationStatus.Draft // Draft Status
            };
            db.EmployeeFbpDeclarations.Add(declaration);
            await db.SaveChangesAsync();

            declarationId = declaration.Id;
            token = ConcurrencyTokenHelper.ToHeader(declaration.xmin);
        });

        var req = new ApproveFbpDeclarationRequest { Id = declarationId, IfMatch = token };

        var client = CreateIdempotentClient(token);
        var (rsp, _) =
            await client.POSTAsync<ApproveFbpDeclarationEndpoint, ApproveFbpDeclarationRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }
}