using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Common;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.FbpDeclarations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.FbpDeclarations;

public class GetMyFbpDeclarationsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetMyFbpDeclarations_ReturnsOnlyMyRecords()
    {
        var otherEmployeeId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid(); // Pre-generate the user ID

        await ExecuteDbContextAsync(async db =>
        {
            // Generate second employee and link them properly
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

            await db.EmployeeFbpDeclarations.AddRangeAsync(
                new EmployeeFbpDeclaration
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, // ME
                    FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"),
                    Status = FbpDeclarationStatus.Submitted
                },
                new EmployeeFbpDeclaration
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = otherEmployeeId, // OTHER
                    FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"),
                    Status = FbpDeclarationStatus.Submitted
                });
            await db.SaveChangesAsync();
        });

        var req = new GetMyFbpDeclarationsRequest();
        var client = CreateClient();
        var (rsp, res) =
            await client
                .GETAsync<GetMyFbpDeclarationsEndpoint, GetMyFbpDeclarationsRequest,
                    Paging<FbpDeclarationResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1); // Should only see my own
        res.Data.First().EmployeeId.ShouldBe(DefaultEmployeeId);
    }
}