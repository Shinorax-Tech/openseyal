using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Common;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Investments;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.TaxDeclarations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.TaxDeclarations;

public class GetTaxDeclarationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetDeclaration_AsOwner_ReturnsOk()
    {
        var declarationId = Guid.Empty;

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
        });

        var client = CreateClient();
        var req = new GetTaxDeclarationRequest { Id = declarationId };

        var (rsp, res) =
            await client.GETAsync<GetTaxDeclarationEndpoint, GetTaxDeclarationRequest, TaxDeclarationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(declarationId);
        res.EmployeeId.ShouldBe(DefaultEmployeeId);
    }

    [Fact]
    public async Task GetDeclaration_AsNonOwnerWithoutPermission_ReturnsNotFound()
    {
        var declarationId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            // Seed a dynamic auxiliary user/employee and assign the declaration to THEM
            var otherUserId = Guid.NewGuid();
            var otherEmployeeId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = otherUserId, ClerkId = Guid.NewGuid().ToString(), Email = $"other_{Guid.NewGuid():N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });
            db.Employees.Add(
                new()
                {
                    Id = otherEmployeeId,
                    UserId = otherUserId,
                    OrganizationId = DefaultOrganizationId,
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                        }
                    ]
                });

            var declaration = new InvestmentDeclaration
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = otherEmployeeId,
                FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"),
                Status = InvestmentDeclarationStatus.Submitted
            };
            db.InvestmentDeclarations.Add(declaration);
            await db.SaveChangesAsync();

            declarationId = declaration.Id;
        });

        // Use a client that drops the PayrollRead permission so they act as a restricted employee
        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); });

        var req = new GetTaxDeclarationRequest { Id = declarationId };
        var (rsp, _) =
            await client.GETAsync<GetTaxDeclarationEndpoint, GetTaxDeclarationRequest, TaxDeclarationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetDeclaration_AsSupervisorWithoutPayrollOrTaxApprovalPermission_ReturnsNotFound()
    {
        var declarationId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var subordinateUserId = Guid.NewGuid();
            var subordinateEmployeeId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = subordinateUserId, ClerkId = Guid.NewGuid().ToString(),
                    Email = $"subordinate_{Guid.NewGuid():N}@test.com", OrganizationId = DefaultOrganizationId
                });
            db.Employees.Add(
                new()
                {
                    Id = subordinateEmployeeId,
                    UserId = subordinateUserId,
                    OrganizationId = DefaultOrganizationId,
                    Supervisors = [new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId }],
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                        }
                    ]
                });
            db.InvestmentDeclarations.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = subordinateEmployeeId,
                    FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"),
                    Status = InvestmentDeclarationStatus.Submitted
                });
            await db.SaveChangesAsync();

            declarationId = await db.InvestmentDeclarations
                                    .Where(d => d.EmployeeId == subordinateEmployeeId)
                                    .Select(d => d.Id)
                                    .SingleAsync();
        });

        var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"));
        var (rsp, _) =
            await client.GETAsync<GetTaxDeclarationEndpoint, GetTaxDeclarationRequest, TaxDeclarationResponse>(
                new() { Id = declarationId });

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetDeclaration_AsTaxDeclarationApprover_ReturnsOk()
    {
        var declarationId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var otherUserId = Guid.NewGuid();
            var otherEmployeeId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = otherUserId, ClerkId = Guid.NewGuid().ToString(),
                    Email = $"approver_{Guid.NewGuid():N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });
            db.Employees.Add(
                new()
                {
                    Id = otherEmployeeId,
                    UserId = otherUserId,
                    OrganizationId = DefaultOrganizationId,
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                        }
                    ]
                });
            var declaration = new InvestmentDeclaration
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = otherEmployeeId,
                FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"),
                Status = InvestmentDeclarationStatus.Submitted
            };
            db.InvestmentDeclarations.Add(declaration);
            await db.SaveChangesAsync();
            declarationId = declaration.Id;
        });

        var client = CreateClient(c => c.DefaultRequestHeaders.Add(
            "X-Test-Permissions",
            AppPermissions.TaxDeclarationsApprove));
        var (rsp, response) =
            await client.GETAsync<GetTaxDeclarationEndpoint, GetTaxDeclarationRequest, TaxDeclarationResponse>(
                new() { Id = declarationId });

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Id.ShouldBe(declarationId);
    }
}