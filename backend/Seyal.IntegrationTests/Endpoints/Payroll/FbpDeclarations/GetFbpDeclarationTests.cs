using System.Net;
using System.Text.Json;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Common;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Common.Lookups;
using Seyal.Features.Payroll.FbpDeclarations;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.FbpDeclarations;

public class GetFbpDeclarationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetFbpDeclaration_ValidId_ReturnsExpectedData()
    {
        var declarationId = Guid.Empty;
        var componentId = Guid.NewGuid();
        var componentName = $"Fuel_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            db.ReimbursementComponents.Add(
                new()
                {
                    Id = componentId, OrganizationId = DefaultOrganizationId, DisplayName = componentName,
                    ReimbursementType = ReimbursementType.FuelReimbursement, IsFbpComponent = true
                });
            var declaration = new EmployeeFbpDeclaration
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"), Status = FbpDeclarationStatus.Submitted,
                TotalFbpPool = 100000m, TotalAllocated = 50000m,
                Allocations = [new() { ReimbursementComponentId = componentId, DeclaredAmount = 50000m }]
            };
            db.EmployeeFbpDeclarations.Add(declaration);
            await db.SaveChangesAsync();

            declarationId = declaration.Id;
        });

        var client = CreateClient();
        var req = new GetFbpDeclarationRequest { Id = declarationId };

        var (rsp, res) =
            await client.GETAsync<GetFbpDeclarationEndpoint, GetFbpDeclarationRequest, FbpDeclarationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(declarationId);
        res.FiscalYear.ShouldBe("2024-2025");
        res.Status.ShouldBe(FbpDeclarationStatus.Submitted);
        res.EmployeeId.ShouldBe(DefaultEmployeeId);
        res.EmployeeName.ShouldNotBeNull();
        res.Allocations.ShouldHaveSingleItem().ReimbursementComponentName.ShouldBe(componentName);

        var (listRsp, list) = await client
                                  .GETAsync<GetFbpDeclarationsEndpoint, GetFbpDeclarationsRequest,
                                      Paging<FbpDeclarationResponse>>(
                                      new()
                                      {
                                          Filter = $"Id={declarationId},FiscalYear=2024-2025",
                                          OrderBy = "TotalAllocated desc", PageSize = 1
                                      });
        listRsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        list.Count.ShouldBe(1);
        JsonSerializer.Serialize(list.Data.Single()).ShouldBe(JsonSerializer.Serialize(res));

        var (myRsp, myList) = await client
                                  .GETAsync<GetMyFbpDeclarationsEndpoint, GetMyFbpDeclarationsRequest,
                                      Paging<FbpDeclarationResponse>>(
                                      new() { Filter = $"Id={declarationId}", PageSize = 1 });
        myRsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        myList.Count.ShouldBe(1);
        JsonSerializer.Serialize(myList.Data.Single())
                      .ShouldBe(JsonSerializer.Serialize(res)); // Might be a single space " " if names aren't seeded
        res.TotalFbpPool.ShouldBe(100000m);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task PayrollApproveOnly_ListDetailAndFilterRespectBranchScope(bool inScope)
    {
        var (employeeId, branchId, declarationId) = await ExecuteDbContextAsync(async db =>
        {
            var (_, employee) = await ScopedRecordTestData.SeedAsync(db, DefaultOrganizationId, DefaultEmployeeId);
            var declaration = new EmployeeFbpDeclaration
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id,
                FiscalPeriod = FiscalPeriod.FromIndianFiscalYear(2024), Status = FbpDeclarationStatus.Submitted
            };
            db.EmployeeFbpDeclarations.Add(declaration);
            await db.SaveChangesAsync();

            return (employee.Id, declaration.BranchId, declaration.Id);
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.PayrollApprove);
            PermissionScopeClaim[] scopes =
            [
                new(
                    AppPermissions.PayrollApprove,
                    false,
                    [inScope ? branchId : DefaultBranchId])
            ];
            c.DefaultRequestHeaders.Add("X-Test-PermissionScopes", JsonSerializer.Serialize(scopes));
        });

        var (detail, response) =
            await client.GETAsync<GetFbpDeclarationEndpoint, GetFbpDeclarationRequest, FbpDeclarationResponse>(
                new() { Id = declarationId });
        detail.StatusCode.ShouldBe(inScope ? HttpStatusCode.OK : HttpStatusCode.NotFound);
        if (inScope)
            response.Id.ShouldBe(declarationId);

        var (queue, declarations) =
            await client
                .GETAsync<GetFbpDeclarationsEndpoint, GetFbpDeclarationsRequest, Paging<FbpDeclarationResponse>>(
                    new() { Filter = $"Id={declarationId}" });
        queue.StatusCode.ShouldBe(HttpStatusCode.OK);
        declarations.Data.Select(d => d.Id).ShouldBe(inScope ? new[] { declarationId } : []);

        var (filter, employees) = await client
                                      .GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                                          new() { Context = LookupContext.FbpDeclarationFilter });
        filter.StatusCode.ShouldBe(HttpStatusCode.OK);
        employees.Data.Select(e => e.Id).ShouldBe(inScope ? new[] { employeeId } : []);
    }
}