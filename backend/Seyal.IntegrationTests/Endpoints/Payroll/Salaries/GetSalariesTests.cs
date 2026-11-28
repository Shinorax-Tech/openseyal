using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Salaries;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Salaries;

public class GetSalariesTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetSalaries_Filtering_Succeeds()
    {
        var emp1Id = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var user1 = new User
            {
                OrganizationId = DefaultOrganizationId,
                Id = Guid.NewGuid(), Email = $"getssal_{Guid.NewGuid():N}@test.com", ClerkId = Guid.NewGuid().ToString()
            };
            db.Users.Add(user1);
            db.Employees.Add(
                new()
                {
                    Id = emp1Id,
                    OrganizationId = DefaultOrganizationId,
                    UserId = user1.Id,
                    Status = EmployeeStatus.Active,
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                        }
                    ]
                });

            await db.Salaries.AddRangeAsync(
                new Salary
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = emp1Id,
                    EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-10)), AnnualCtc = 42000
                },
                new Salary
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = emp1Id,
                    EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow), AnnualCtc = 55000
                },
                new Salary
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = emp1Id,
                    EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10)), AnnualCtc = 90000
                });
            await db.SaveChangesAsync();
        });

        // Filter explicitly by the isolated employee to avoid pollution from other test cases
        var req = new GetSalariesRequest
        {
            Filter = $"EmployeeId={emp1Id},AnnualCtc>50000",
            OrderBy = "AnnualCtc desc"
        };

        var client = CreateClient();

        var (rsp, res) = await client.GETAsync<GetSalariesEndpoint, GetSalariesRequest, Paging<SalaryResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(2);
        res.Data.First().AnnualCtc.ShouldBe(90000);
        res.Data.Last().AnnualCtc.ShouldBe(55000);
    }

    [Fact]
    public async Task GetSalaries_AsSupervisorWithoutPayrollRead_ReturnsOnlyOwnSalary()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var subordinateUserId = Guid.NewGuid();
            var subordinateEmployeeId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = subordinateUserId, ClerkId = Guid.NewGuid().ToString(),
                    Email = $"salary_subordinate_{Guid.NewGuid():N}@test.com", OrganizationId = DefaultOrganizationId
                });
            db.Employees.Add(
                new()
                {
                    Id = subordinateEmployeeId,
                    UserId = subordinateUserId,
                    OrganizationId = DefaultOrganizationId,
                    Status = EmployeeStatus.Active,
                    Supervisors = [new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId }],
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                        }
                    ]
                });
            await db.Salaries.AddRangeAsync(
                new Salary
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow), AnnualCtc = 100000m
                },
                new Salary
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = subordinateEmployeeId,
                    EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow), AnnualCtc = 250000m
                });
            await db.SaveChangesAsync();
        });

        var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"));
        var (rsp, response) =
            await client.GETAsync<GetSalariesEndpoint, GetSalariesRequest, Paging<SalaryResponse>>(new());

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Data.Select(s => s.EmployeeId).ShouldBe([DefaultEmployeeId]);
    }

    [Fact]
    public async Task GetSalaries_FilterByEmployeeCode_ReturnsMatchingRecord()
    {
        var testCode = $"SAL-{Guid.NewGuid():N}"[..12].ToUpperInvariant();
        var empId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                OrganizationId = DefaultOrganizationId,
                Id = Guid.NewGuid(), Email = $"sal_{Guid.NewGuid():N}@test.com", ClerkId = Guid.NewGuid().ToString()
            };
            db.Users.Add(user);
            db.Employees.Add(
                new()
                {
                    Id = empId,
                    OrganizationId = DefaultOrganizationId,
                    UserId = user.Id,
                    Status = EmployeeStatus.Active,
                    EmployeeCode = testCode,
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                        }
                    ]
                });

            await db.Salaries.AddAsync(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = empId,
                    EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow), AnnualCtc = 75000
                });
            await db.SaveChangesAsync();
        });

        var client = CreateClient();
        var req = new GetSalariesRequest
        {
            Filter = $"EmployeeCode={testCode}"
        };

        var (rsp, res) = await client.GETAsync<GetSalariesEndpoint, GetSalariesRequest, Paging<SalaryResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);
        res.Data.First().EmployeeCode.ShouldBe(testCode);
        res.Data.First().AnnualCtc.ShouldBe(75000);
    }
}