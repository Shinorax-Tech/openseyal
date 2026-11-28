using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Salaries;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Salaries;

public class GetMySalaryTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetMySalary_ActiveSalary_ReturnsExpected()
    {
        var activeSalaryId = Guid.Empty;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var customUserId = Guid.NewGuid();
        var customEmpId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            db.Users.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    Id = customUserId, Email = $"getmy_{customUserId:N}@test.com", ClerkId = customUserId.ToString()
                });
            db.Employees.Add(
                new()
                {
                    Id = customEmpId,
                    OrganizationId = DefaultOrganizationId,
                    UserId = customUserId,
                    Status = EmployeeStatus.Active,
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                        }
                    ]
                });

            var oldSalary = new Salary
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = customEmpId,
                EffectiveFrom = today.AddDays(-365),
                EffectiveTo = today.AddDays(-1),
                AnnualCtc = 40000
            };
            db.Salaries.Add(oldSalary);
            await db.SaveChangesAsync();

            var currentSalary = new Salary
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = customEmpId,
                EffectiveFrom = today,
                PreviousSalaryId = oldSalary.Id,
                AnnualCtc = 55000
            };
            db.Salaries.Add(currentSalary);
            await db.SaveChangesAsync();

            activeSalaryId = currentSalary.Id;
        });

        // Use custom headers to act as the isolated employee
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-UserId", customUserId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OrganizationId", DefaultOrganizationId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", customEmpId.ToString());
        });

        var (rsp, res) = await client.GETAsync<GetMySalaryEndpoint, SalaryResponse>();

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();

        // It should resolve the current active slice for customEmpId
        res.Id.ShouldBe(activeSalaryId);
        res.EmployeeId.ShouldBe(customEmpId);
        res.AnnualCtc.ShouldBe(55000);
        res.EffectiveTo.ShouldBeNull();
    }
}