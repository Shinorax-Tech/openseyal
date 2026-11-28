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

public class FinalizePayrollRunTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task FinalizePayrollRun_DraftRun_FinalizesSuccessfully()
    {
        var runId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var branch = await db.Branches.SingleAsync(b => b.Id == DefaultBranchId);
            branch.Currency = CurrencyCode.USD;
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
                PayPeriodStart = new(2025, 11, 1), PayPeriodEnd = new(2025, 11, 30)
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

        var req = new FinalizePayrollRunRequest { Id = runId, IfMatch = token };
        var client = CreateIdempotentClient(token);

        var (rsp, res) =
            await client.POSTAsync<FinalizePayrollRunEndpoint, FinalizePayrollRunRequest, PayrollRunResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.Currency.ShouldBe(CurrencyCode.USD);

        var finalizedRun = await FindEntityAsync<PayrollRun>(runId);
        finalizedRun.ShouldNotBeNull();
        finalizedRun.Status.ShouldBe(PayrollRunStatus.Generated);

        var finalizedPayslip =
            await ExecuteDbContextAsync(async db => await db.PaySlips.FirstAsync(p => p.PayrollRunId == runId));
        finalizedPayslip!.Status.ShouldBe(PayslipStatus.Generated);
    }

    [Fact]
    public async Task FinalizePayrollRun_AlreadyGeneratedRun_ReturnsConflict()
    {
        var runId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var run = new PayrollRun
            {
                BranchId = DefaultBranchId,
                OrganizationId = DefaultOrganizationId, Status = PayrollRunStatus.Generated,
                PayPeriodStart = new(2025, 12, 1), PayPeriodEnd = new(2025, 12, 31)
            };
            db.PayrollRuns.Add(run);
            await db.SaveChangesAsync();

            runId = run.Id;
            token = ConcurrencyTokenHelper.ToHeader(run.xmin);
        });

        var req = new FinalizePayrollRunRequest { Id = runId, IfMatch = token };
        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client.POSTAsync<FinalizePayrollRunEndpoint, FinalizePayrollRunRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("must be in Draft status");
    }
}