using System.Net;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Runs;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Runs;

public class GetPayrollRunTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(CurrencyCode.INR), InlineData(CurrencyCode.USD), InlineData(null)]
    public async Task GetPayrollRun_ValidId_ReturnsAggregatedTotals(CurrencyCode? currency)
    {
        var runId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var branch = await db.Branches.SingleAsync(b => b.Id == DefaultBranchId);
            branch.Currency = currency;
            var salary = new Salary
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, EffectiveFrom = new(2024, 1, 1),
                AnnualCtc = 60000m
            };
            db.Salaries.Add(salary);

            var run = new PayrollRun
            {
                BranchId = DefaultBranchId,
                OrganizationId = DefaultOrganizationId,
                PayPeriodStart = new(2025, 3, 1),
                PayPeriodEnd = new(2025, 3, 31),
                Status = PayrollRunStatus.Generated
            };
            db.PayrollRuns.Add(run);

            var slip = new PaySlip
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, SalaryId = salary.Id,
                PayrollRunId = run.Id,
                PayPeriodStart = new(2025, 3, 1), PayPeriodEnd = new(2025, 3, 31),
                Status = PayslipStatus.Generated, GrossPay = 5000m, TotalDeductions = 500m, NetPay = 4500m
            };
            db.PaySlips.Add(slip);
            await db.SaveChangesAsync();

            runId = run.Id;
        });

        var req = new GetPayrollRunRequest { Id = runId };
        var client = CreateClient();

        var (rsp, res) = await client.GETAsync<GetPayrollRunEndpoint, GetPayrollRunRequest, PayrollRunResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Currency.ShouldBe(currency ?? CurrencyCode.XXX);
        res.Id.ShouldBe(runId);
        res.Status.ShouldBe(PayrollRunStatus.Generated);
        res.TotalEmployeesProcessed.ShouldBe(1);
        res.TotalGrossPay.ShouldBe(5000m);
        res.TotalNetPay.ShouldBe(4500m);

        var (listRsp, list) =
            await client.GETAsync<GetPayrollRunsEndpoint, GetPayrollRunsRequest, Paging<PayrollRunResponse>>(
                new() { Filter = $"Id={runId}" });
        listRsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        list.Count.ShouldBe(1);
        list.Data.Single().Currency.ShouldBe(currency ?? CurrencyCode.XXX);
    }
}