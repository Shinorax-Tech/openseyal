using System.Net;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services.Payroll;
using Seyal.Features.Payroll.Runs;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Runs;

public class GetBranchPayrollAllocationsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetBranchPayrollAllocations_FiltersByRunAndReturnsPayslipCurrency()
    {
        var runIds = await ExecuteDbContextAsync(async db =>
        {
            var branch = await db.Branches.SingleAsync(b => b.Id == DefaultBranchId);
            branch.Currency = CurrencyCode.USD;
            var employee = await db.Employees.SingleAsync(e => e.Id == DefaultEmployeeId);
            var salary = new Salary
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id, EffectiveFrom = new(2025, 1, 1)
            };
            db.Salaries.Add(salary);

            var runIds = new List<Guid>();

            foreach (var month in new[] { 1, 2 })
            {
                var date = new DateOnly(2025, month, 1);
                var run = new PayrollRun
                {
                    OrganizationId = DefaultOrganizationId, BranchId = branch.Id,
                    PayPeriodStart = date, PayPeriodEnd = date, PayDate = date
                };
                var slip = new PaySlip
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id, SalaryId = salary.Id,
                    PayPeriodStart = date, PayPeriodEnd = date,
                    LineItems =
                    [
                        new() { OrganizationId = DefaultOrganizationId, ComponentName = "Basic", Amount = month * 100m }
                    ]
                };
                run.PaySlips.Add(slip);
                db.PayrollRuns.Add(run);
                db.PayslipBranchAllocations.AddRange(
                    await new PayslipAllocationService(db).CalculateAsync(slip, employee, default));
                runIds.Add(run.Id);
            }

            await db.SaveChangesAsync();

            return runIds;
        });

        var client = CreateClient();
        var (first, filtered) = await client
                                    .GETAsync<GetBranchPayrollAllocationsEndpoint, BranchPayrollAllocationQuery,
                                        Paging<BranchPayrollAllocationResponse>>(new() { PayrollRunId = runIds[0] });
        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        var row = filtered.Data.Single();
        row.PayrollRunId.ShouldBe(runIds[0]);
        row.Currency.ShouldBe(CurrencyCode.USD);
        row.Amount.ShouldBe(100m);

        var (second, gridified) = await client
                                      .GETAsync<GetBranchPayrollAllocationsEndpoint, BranchPayrollAllocationQuery,
                                          Paging<BranchPayrollAllocationResponse>>(
                                          new() { Filter = $"PayrollRunId={runIds[1]}" });
        second.StatusCode.ShouldBe(HttpStatusCode.OK);
        gridified.Data.Single().Amount.ShouldBe(200m);
    }
}