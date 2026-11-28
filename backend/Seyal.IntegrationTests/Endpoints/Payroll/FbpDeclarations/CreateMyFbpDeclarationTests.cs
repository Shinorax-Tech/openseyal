using System.Net;
using FastEndpoints;
using Seyal.Domain.Common;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.FbpDeclarations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.FbpDeclarations;

public class CreateMyFbpDeclarationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData("2024-2025"), InlineData("2024-25"), InlineData("FY24-25")]
    public async Task CreateMyFbpDeclaration_Valid_Succeeds(string fiscalYear)
    {
        var componentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            FbpTestSalary.Add(db, DefaultOrganizationId, DefaultEmployeeId, new(2024, 4, 1));
            var component = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId,
                DisplayName = "Fuel FBP",
                ReimbursementType = ReimbursementType.FuelReimbursement,
                IsFbpComponent = true,
                Status = ComponentStatus.Active
            };
            db.ReimbursementComponents.Add(component);
            await db.SaveChangesAsync();

            componentId = component.Id;
        });

        var req = new CreateMyFbpDeclarationRequest
        {
            FiscalYear = fiscalYear,
            TotalFbpPool = 100000m,
            Status = FbpDeclarationStatus.Submitted,
            Allocations =
            [
                new() { ReimbursementComponentId = componentId, DeclaredAmount = 50000m }
            ]
        };

        var client = CreateIdempotentClient();
        client.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        var (rsp, res) =
            await client
                .POSTAsync<CreateMyFbpDeclarationEndpoint, CreateMyFbpDeclarationRequest, FbpDeclarationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.FiscalYear.ShouldBe("2024-2025");
        res.TotalAllocated.ShouldBe(50000m);
        res.Allocations.Count.ShouldBe(1);
        res.Allocations.First().ApprovedAmount.ShouldBe(0m); // HR approves later
    }

    [Fact]
    public async Task CreateMyFbpDeclaration_PoolOverApplicableSalary_ReturnsBadRequest()
    {
        await ExecuteDbContextAsync(async db =>
        {
            FbpTestSalary.Add(db, DefaultOrganizationId, DefaultEmployeeId, new(2024, 4, 1), 1000m, new(2024, 9, 30));
            FbpTestSalary.Add(db, DefaultOrganizationId, DefaultEmployeeId, new(2024, 10, 1), 2000m);
            await db.SaveChangesAsync();
        });

        var client = CreateIdempotentClient();
        var req = new CreateMyFbpDeclarationRequest { FiscalYear = "2024-2025", TotalFbpPool = 18000.01m };
        var (rejected, _) =
            await client.POSTAsync<CreateMyFbpDeclarationEndpoint, CreateMyFbpDeclarationRequest, EmptyResponse>(req);
        rejected.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await rejected.Content.ReadAsStringAsync()).ShouldContain("fiscal-year payroll FBP pool");

        ScopedRecordTestData.NewKey(client);
        req.TotalFbpPool = 18000m;
        var (accepted, result) =
            await client
                .POSTAsync<CreateMyFbpDeclarationEndpoint, CreateMyFbpDeclarationRequest, FbpDeclarationResponse>(req);
        accepted.StatusCode.ShouldBe(HttpStatusCode.Created);
        result.TotalFbpPool.ShouldBe(18000m);
    }

    [Fact]
    public async Task CreateMyFbpDeclaration_DuplicateFiscalYear_ReturnsConflict()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.EmployeeFbpDeclarations.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025")
                });
            await db.SaveChangesAsync();
        });

        var req = new CreateMyFbpDeclarationRequest { FiscalYear = "2024-2025", TotalFbpPool = 1000m };

        var client = CreateIdempotentClient();
        var (rsp, _) =
            await client.POSTAsync<CreateMyFbpDeclarationEndpoint, CreateMyFbpDeclarationRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("An FBP declaration for this fiscal year already exists");
    }

    [Fact]
    public async Task CreateMyFbpDeclaration_AllocationsExceedPool_ReturnsBadRequest()
    {
        var componentId = Guid.NewGuid();

        var req = new CreateMyFbpDeclarationRequest
        {
            FiscalYear = "2024-2025",
            TotalFbpPool = 50000m, // Pool is 50k
            Allocations =
            [
                new() { ReimbursementComponentId = componentId, DeclaredAmount = 60000m } // Request 60k
            ]
        };

        var client = CreateIdempotentClient();
        var (rsp, _) =
            await client.POSTAsync<CreateMyFbpDeclarationEndpoint, CreateMyFbpDeclarationRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Total allocated amount cannot exceed the Total FBP Pool");
    }

    [Fact]
    public async Task CreateMyFbpDeclaration_InvalidComponent_ReturnsBadRequest()
    {
        var componentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = "Invalid",
                IsFbpComponent = false, // Not an FBP component
                Status = ComponentStatus.Active
            };
            db.ReimbursementComponents.Add(component);
            await db.SaveChangesAsync();
            componentId = component.Id;
        });

        var req = new CreateMyFbpDeclarationRequest
        {
            FiscalYear = "2024-2025", TotalFbpPool = 50000m,
            Allocations = [new() { ReimbursementComponentId = componentId, DeclaredAmount = 10000m }]
        };

        var client = CreateIdempotentClient();
        var (rsp, _) =
            await client.POSTAsync<CreateMyFbpDeclarationEndpoint, CreateMyFbpDeclarationRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}