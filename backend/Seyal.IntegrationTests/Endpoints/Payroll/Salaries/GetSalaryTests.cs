using System.Net;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Salaries;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Salaries;

public class GetSalaryTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(CurrencyCode.INR), InlineData(CurrencyCode.USD), InlineData(null)]
    public async Task GetSalary_ValidId_ReturnsExpectedPayload(CurrencyCode? currency)
    {
        var salaryId = Guid.Empty;
        var emp1Id = Guid.NewGuid();
        var uniqueCompName = $"Basic_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            var branch = await db.Branches.SingleAsync(b => b.Id == DefaultBranchId);
            branch.Currency = currency;
            var user1 = new User
            {
                OrganizationId = DefaultOrganizationId,
                Id = Guid.NewGuid(), Email = $"getsal_{Guid.NewGuid():N}@test.com", ClerkId = Guid.NewGuid().ToString()
            };
            db.Users.Add(user1);
            db.Employees.Add(
                new()
                {
                    Id = emp1Id,
                    OrganizationId = DefaultOrganizationId,
                    UserId = user1.Id,
                    Status = EmployeeStatus.Active,
                    JoinedAt = new(2025, 1, 1),
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = new(2025, 1, 1),
                            BranchId = DefaultBranchId
                        }
                    ]
                });

            var c1 = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = uniqueCompName, EarningType = EarningType.Basic,
                Status = ComponentStatus.Active, ValueType = ComponentValueType.Percentage
            };
            db.EarningComponents.Add(c1);
            await db.SaveChangesAsync();

            var salary = new Salary
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = emp1Id,
                EffectiveFrom = new(2025, 1, 1),
                AnnualCtc = 150000
            };
            db.Salaries.Add(salary);
            await db.SaveChangesAsync();

            db.SalaryEarnings.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, SalaryId = salary.Id, EarningComponentId = c1.Id,
                    CalculationType = ComponentValueType.Percentage, Value = 40
                });
            await db.SaveChangesAsync();

            salaryId = salary.Id;

            // The employee now works in a branch with another currency; the salary keeps its captured owner.
            var destination = new Branch
            {
                OrganizationId = DefaultOrganizationId, Name = "London", Code = "LON", Currency = CurrencyCode.GBP
            };
            db.Branches.Add(destination);
            var employee = await db.Employees.Include(e => e.Assignments).SingleAsync(e => e.Id == emp1Id);
            employee.Assignments.Single().EffectiveTo = new(2025, 2, 1);
            db.EmployeeAssignments.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = emp1Id, BranchId = destination.Id,
                    EffectiveFrom = new(2025, 2, 1)
                });
            await db.SaveChangesAsync();
        });

        var req = new GetSalaryRequest { Id = salaryId };
        var client = CreateClient();

        var (rsp, res) = await client.GETAsync<GetSalaryEndpoint, GetSalaryRequest, SalaryResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Currency.ShouldBe(currency ?? CurrencyCode.XXX);
        res.Id.ShouldBe(salaryId);
        res.EmployeeId.ShouldBe(emp1Id);
        res.AnnualCtc.ShouldBe(150000);
        res.Earnings.Count.ShouldBe(1);
        res.Earnings.First().EarningComponentName.ShouldBe(uniqueCompName);
        res.Earnings.First().CalculationType.ShouldBe(ComponentValueType.Percentage);

        var (listRsp, list) = await client.GETAsync<GetSalariesEndpoint, GetSalariesRequest, Paging<SalaryResponse>>(
                                  new() { Filter = $"Id={salaryId}" });
        listRsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        list.Count.ShouldBe(1);
        list.Data.Single().Currency.ShouldBe(currency ?? CurrencyCode.XXX);
        list.Data.Single().Earnings.ShouldBeEmpty();
        list.Data.Single().Deductions.ShouldBeEmpty();
        list.Data.Single().ConcurrencyToken.ShouldBe(res.ConcurrencyToken);
    }

    [Fact]
    public async Task GetSalary_SubordinateWithoutPayrollRead_ReturnsNotFound()
    {
        var salaryId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var subordinateUserId = Guid.NewGuid();
            var subordinateEmployeeId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = subordinateUserId, ClerkId = Guid.NewGuid().ToString(),
                    Email = $"salary_detail_subordinate_{Guid.NewGuid():N}@test.com",
                    OrganizationId = DefaultOrganizationId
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
            var salary = new Salary
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = subordinateEmployeeId,
                EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow), AnnualCtc = 250000m
            };
            db.Salaries.Add(salary);
            await db.SaveChangesAsync();
            salaryId = salary.Id;
        });

        var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"));
        var (rsp, _) =
            await client.GETAsync<GetSalaryEndpoint, GetSalaryRequest, SalaryResponse>(new() { Id = salaryId });

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}