using System.Net;
using FastEndpoints;
using Seyal.Domain.Common;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.FbpDeclarations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.FbpDeclarations;

public class UpdateMyFbpDeclarationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateMyFbpDeclaration_Valid_Succeeds()
    {
        var declarationId = Guid.Empty;
        var componentId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            FbpTestSalary.Add(db, DefaultOrganizationId, DefaultEmployeeId, new(2024, 4, 1));
            var component = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = "Fuel FBP",
                ReimbursementType = ReimbursementType.FuelReimbursement, IsFbpComponent = true,
                Status = ComponentStatus.Active
            };
            db.ReimbursementComponents.Add(component);

            var declaration = new EmployeeFbpDeclaration
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"), TotalFbpPool = 100000m,
                Status = FbpDeclarationStatus.Draft,
                Allocations = []
            };
            db.EmployeeFbpDeclarations.Add(declaration);
            await db.SaveChangesAsync();

            declarationId = declaration.Id;
            componentId = component.Id;
            token = ConcurrencyTokenHelper.ToHeader(declaration.xmin);
        });

        var req = new UpdateMyFbpDeclarationRequest
        {
            Id = declarationId, IfMatch = token,
            Status = FbpDeclarationStatus.Submitted, // Changing status
            TotalFbpPool = 100000m,
            Allocations = [new() { ReimbursementComponentId = componentId, DeclaredAmount = 50000m }]
        };

        var client = CreateIdempotentClient(token);
        client.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        req.TotalFbpPool = 120000.01m;
        var (overBudget, _) =
            await client.PATCHAsync<UpdateMyFbpDeclarationEndpoint, UpdateMyFbpDeclarationRequest, EmptyResponse>(req);
        overBudget.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await overBudget.Content.ReadAsStringAsync()).ShouldContain("fiscal-year payroll FBP pool");

        ScopedRecordTestData.NewKey(client);
        req.TotalFbpPool = 100000m;
        var (rsp, _) =
            await client.PATCHAsync<UpdateMyFbpDeclarationEndpoint, UpdateMyFbpDeclarationRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var updated = await FindEntityAsync<EmployeeFbpDeclaration>(declarationId);
        updated.ShouldNotBeNull();
        updated.Status.ShouldBe(FbpDeclarationStatus.Submitted);
        updated.TotalAllocated.ShouldBe(50000m);
        updated.Allocations.Count.ShouldBe(1);
    }

    [Fact]
    public async Task UpdateMyFbpDeclaration_NonDraftStatus_ReturnsConflict()
    {
        var declarationId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var declaration = new EmployeeFbpDeclaration
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"), TotalFbpPool = 100000m,
                Status = FbpDeclarationStatus.Approved // Status Approved
            };
            db.EmployeeFbpDeclarations.Add(declaration);
            await db.SaveChangesAsync();

            declarationId = declaration.Id;
            token = ConcurrencyTokenHelper.ToHeader(declaration.xmin);
        });

        var req = new UpdateMyFbpDeclarationRequest
            { Id = declarationId, IfMatch = token, Status = FbpDeclarationStatus.Submitted };

        var client = CreateIdempotentClient(token);
        var (rsp, _) =
            await client.PATCHAsync<UpdateMyFbpDeclarationEndpoint, UpdateMyFbpDeclarationRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Cannot modify");
    }
}