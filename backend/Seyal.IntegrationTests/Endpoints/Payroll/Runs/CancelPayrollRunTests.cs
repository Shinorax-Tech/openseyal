using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.Runs;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Runs;

public class CancelPayrollRunTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task CancelPayrollRun_DraftRun_CancelsSuccessfully()
    {
        var runId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var salary = new Salary
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, EffectiveFrom = new(2025, 1, 1),
                AnnualCtc = 50000m
            };
            db.Salaries.Add(salary);

            var run = new PayrollRun
            {
                BranchId = DefaultBranchId,
                OrganizationId = DefaultOrganizationId, Status = PayrollRunStatus.Draft,
                PayPeriodStart = new(2025, 9, 1), PayPeriodEnd = new(2025, 9, 30)
            };
            db.PayrollRuns.Add(run);

            var payslip = new PaySlip
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, SalaryId = salary.Id,
                PayrollRunId = run.Id,
                Status = PayslipStatus.Draft, PayPeriodStart = run.PayPeriodStart, PayPeriodEnd = run.PayPeriodEnd
            };
            db.PaySlips.Add(payslip);

            await db.SaveChangesAsync();

            runId = run.Id;
            token = ConcurrencyTokenHelper.ToHeader(run.xmin);
        });

        var req = new CancelPayrollRunRequest { Id = runId, IfMatch = token };
        var client = CreateIdempotentClient(token);

        var (rsp, _) = await client.POSTAsync<CancelPayrollRunEndpoint, CancelPayrollRunRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var canceledRun = await FindEntityAsync<PayrollRun>(runId);
        canceledRun.ShouldNotBeNull();
        canceledRun.Status.ShouldBe(PayrollRunStatus.Cancelled);

        var canceledPayslip =
            await ExecuteDbContextAsync(async db => await db.PaySlips.FirstAsync(p => p.PayrollRunId == runId));
        canceledPayslip!.Status.ShouldBe(PayslipStatus.Cancelled);
    }

    [Fact]
    public async Task CancelPayrollRun_PaidRun_ReturnsConflict()
    {
        var runId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var run = new PayrollRun
            {
                BranchId = DefaultBranchId,
                OrganizationId = DefaultOrganizationId, Status = PayrollRunStatus.Paid,
                PayPeriodStart = new(2025, 10, 1), PayPeriodEnd = new(2025, 10, 31)
            };
            db.PayrollRuns.Add(run);
            await db.SaveChangesAsync();

            runId = run.Id;
            token = ConcurrencyTokenHelper.ToHeader(run.xmin);
        });

        var req = new CancelPayrollRunRequest { Id = runId, IfMatch = token };
        var client = CreateIdempotentClient(token);

        var (rsp, _) = await client.POSTAsync<CancelPayrollRunEndpoint, CancelPayrollRunRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("already been marked as Paid");
    }
}