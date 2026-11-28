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

public class MarkPayrollRunPaidTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task MarkPayrollRunPaid_GeneratedRun_MarksPaidSuccessfully()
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
                OrganizationId = DefaultOrganizationId, Status = PayrollRunStatus.Generated,
                PayPeriodStart = new(2026, 1, 1), PayPeriodEnd = new(2026, 1, 31)
            };
            db.PayrollRuns.Add(run);

            var payslip = new PaySlip
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, SalaryId = salary.Id,
                PayrollRunId = run.Id,
                Status = PayslipStatus.Generated, PayPeriodStart = run.PayPeriodStart, PayPeriodEnd = run.PayPeriodEnd
            };
            db.PaySlips.Add(payslip);

            await db.SaveChangesAsync();

            runId = run.Id;
            token = ConcurrencyTokenHelper.ToHeader(run.xmin);
        });

        var req = new MarkPayrollRunPaidRequest { Id = runId, IfMatch = token };
        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client.POSTAsync<MarkPayrollRunPaidEndpoint, MarkPayrollRunPaidRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var paidRun = await FindEntityAsync<PayrollRun>(runId);
        paidRun.ShouldNotBeNull();
        paidRun.Status.ShouldBe(PayrollRunStatus.Paid);

        var paidPayslip =
            await ExecuteDbContextAsync(async db => await db.PaySlips.FirstAsync(p => p.PayrollRunId == runId));
        paidPayslip!.Status.ShouldBe(PayslipStatus.Paid);
    }

    [Fact]
    public async Task MarkPayrollRunPaid_DraftRun_ReturnsConflict()
    {
        var runId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var run = new PayrollRun
            {
                BranchId = DefaultBranchId,
                OrganizationId = DefaultOrganizationId, Status = PayrollRunStatus.Draft,
                PayPeriodStart = new(2026, 2, 1), PayPeriodEnd = new(2026, 2, 28)
            };
            db.PayrollRuns.Add(run);
            await db.SaveChangesAsync();

            runId = run.Id;
            token = ConcurrencyTokenHelper.ToHeader(run.xmin);
        });

        var req = new MarkPayrollRunPaidRequest { Id = runId, IfMatch = token };
        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client.POSTAsync<MarkPayrollRunPaidEndpoint, MarkPayrollRunPaidRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("must be Generated first");
    }
}