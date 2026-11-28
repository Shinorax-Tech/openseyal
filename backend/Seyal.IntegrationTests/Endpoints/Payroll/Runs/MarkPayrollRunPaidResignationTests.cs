using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Resignations;
using Seyal.Features.Payroll.Runs;
using Seyal.IntegrationTests.Endpoints.CoreHR.Resignations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Runs;

public class MarkPayrollRunPaidResignationTests(SeyalAppFixture app) : ResignationTestBase(app)
{
    [Fact]
    public async Task MarkPayrollRunPaid_ResignationSettlement_RecordsSettlementDateAndPreventsWithdrawal()
    {
        var request = await ApproveAsync(await SubmitAsync(15));
        var run = await ExecuteDbContextAsync(async db =>
        {
            var salary = new Salary
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EffectiveFrom = Today.AddYears(-1),
                AnnualCtc = 600000
            };
            db.Salaries.Add(salary);
            var run = new PayrollRun
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId,
                PayrollType = PayrollRunType.FullAndFinalSettlement, Status = PayrollRunStatus.Generated,
                PayPeriodStart = Today, PayPeriodEnd = Today.AddDays(15), PayDate = Today.AddDays(20),
                PaySlips =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, SalaryId = salary.Id,
                        EmployeeSeparationId = request.EmployeeSeparationId, PayPeriodStart = Today,
                        PayPeriodEnd = Today.AddDays(15), Status = PayslipStatus.Generated
                    }
                ]
            };
            db.PayrollRuns.Add(run);
            await db.SaveChangesAsync();

            return run;
        });
        var (withdraw, _) = await CreateIdempotentClient(request.ConcurrencyToken)
                                .POSTAsync<WithdrawMyResignationEndpoint, WithdrawMyResignationRequest, EmptyResponse>(
                                    new() { Id = request.Id });
        withdraw.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var (payment, _) = await CreateIdempotentClient(run.xmin.ToString())
                               .POSTAsync<MarkPayrollRunPaidEndpoint, MarkPayrollRunPaidRequest, EmptyResponse>(
                                   new() { Id = run.Id });
        payment.StatusCode.ShouldBe(HttpStatusCode.OK, await payment.Content.ReadAsStringAsync());
        var separation = (await FindEntityAsync<EmployeeSeparation>(request.EmployeeSeparationId!.Value))!;
        separation.SettlementDone.ShouldBeTrue();
        separation.SettlementDate.ShouldBe(run.PayDate);
    }
}