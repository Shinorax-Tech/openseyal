using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Resignations;
using Seyal.Features.LeaveManagement.LeavePolicies;
using Seyal.Features.Payroll.Payslips;
using Seyal.Features.Payroll.Runs;
using Seyal.IntegrationTests.Endpoints.CoreHR.Resignations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Runs;

public class CreatePayrollRunResignationTests(SeyalAppFixture app) : ResignationTestBase(app)
{
    [Theory, InlineData(false, false, false, false), InlineData(true, false, false, false),
     InlineData(false, true, false, false), InlineData(false, false, true, false), InlineData(false, false, true, true)]
    public async Task CreatePayrollRun_ResignationSettlement_PreservesApprovedInputsAndBenefitSnapshot(bool waive,
        bool organizationBenefits,
        bool statutory,
        bool eligibleAtExit)
    {
        var request = await ApproveAsync(await SubmitAsync(15), waive);
        await ExecuteDbContextAsync(async db =>
        {
            db.PaySchedules.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, PayScheduleType = PayScheduleType.Monthly,
                    WorkingDaysCalculationType = WorkingDaysCalculationType.FixedWorkingDaysPerMonth,
                    FixedWorkingDays = 30
                });
            var basic = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = "Basic", EarningType = EarningType.Basic,
                Status = ComponentStatus.Active, ValueType = ComponentValueType.FlatAmount
            };
            db.EarningComponents.Add(basic);
            var salary = new Salary
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EffectiveFrom = Today.AddMonths(-1), AnnualCtc = 600000,
                Earnings =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EarningComponentId = basic.Id,
                        CalculationType = ComponentValueType.FlatAmount, Value = 50000
                    }
                ]
            };
            db.Salaries.Add(salary);

            if (organizationBenefits)
            {
                db.EarnedLeaveCoverages.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = Today,
                        Regime = EarnedLeaveRegime.OrganizationOnly
                    });
                db.EarnedLeaveBenefitSchedules.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = Today,
                        AllowOrganizationEncashment = true,
                        MaxBalanceDays = 30m, CarryForwardDays = 30m, LeaveYearStartMonth = 1
                    });
                db.EarnedLeaveBenefitCheckpoints.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                        ProcessedThrough = request.ApprovedLastWorkingDay!.Value
                    });
                db.LeaveBalances.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Balance = 3m
                    });
            }

            if (statutory)
            {
                var exit = request.ApprovedLastWorkingDay!.Value;
                var year = new DateOnly(exit.Year, 1, 1);
                var coverage = new EarnedLeaveCoverage
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = year, Regime = EarnedLeaveRegime.OshCode,
                    AppropriateGovernment = OshAppropriateGovernment.Central,
                    ApprovalReference = "Reviewed OSH coverage"
                };
                db.StatutoryLeaveLots.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Coverage = coverage,
                        PeriodStart = year, AvailableFrom = Today, AssessmentThrough = Today,
                        GrantedDays = 0.5m, RemainingDays = 0.5m
                    });
                db.LeaveBalances.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Balance = 0.5m
                    });
                db.EarnedLeaveDayFacts.AddRange(
                    Enumerable.Range(0, exit.DayNumber - year.DayNumber + 1)
                              .Select(i => new EarnedLeaveDayFact
                              {
                                  OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                                  BranchId = DefaultBranchId,
                                  Date = year.AddDays(i), Revision = 1, Evidence = "Reviewed statutory day register",
                                  ReviewedByUserId = DefaultUserId,
                                  Kind = i < (eligibleAtExit ? 180 : 20)
                                             ? OshEarnedLeaveDayKind.Worked
                                             : OshEarnedLeaveDayKind.Neither
                              }));
            }
            await db.SaveChangesAsync();
        });
        StatutoryLeaveCashoutResponse? statutoryQuote = null;
        var statutoryDays = eligibleAtExit ? 9m : 1m;

        if (statutory)
        {
            SetToday(request.ApprovedLastWorkingDay!.Value.AddDays(1));
            var (approved, quote) = await CreateIdempotentClient()
                                        .POSTAsync<ApproveStatutoryLeaveCashoutEndpoint,
                                            ApproveStatutoryLeaveCashoutRequest,
                                            StatutoryLeaveCashoutResponse>(
                                            new()
                                            {
                                                EmployeeId = DefaultEmployeeId,
                                                Kind = StatutoryLeaveCashoutKind.Separation,
                                                AsOf = request.ApprovedLastWorkingDay.Value, Days = statutoryDays,
                                                DailyWage = 1000m, TaxableAmount = 500m,
                                                ReviewedOshWorkerCategory = OshWorkerCategory.Standard,
                                                ApprovedOshRounding = StatutoryEarnedLeaveRounding
                                                    .KeepFractionToTwoDecimals,
                                                WageEvidence = "Verified statutory wage record",
                                                ReviewReference = "Reviewed statutory exit assessment"
                                            });
            approved.StatusCode.ShouldBe(HttpStatusCode.Created, await approved.Content.ReadAsStringAsync());
            statutoryQuote = quote.ShouldNotBeNull();
            statutoryQuote.UnpostedSeparationDays.ShouldBe(statutoryDays - 0.5m);
            var quoteRead = await CreateClient().GetAsync(approved.Headers.Location.ShouldNotBeNull());
            quoteRead.StatusCode.ShouldBe(HttpStatusCode.OK);

            if (eligibleAtExit)
            {
                var (grant, _) = await CreateIdempotentClient()
                                     .POSTAsync<GrantStatutoryEarnedLeaveEndpoint, GrantStatutoryEarnedLeaveRequest,
                                         EmptyResponse>(
                                         new()
                                         {
                                             EmployeeId = DefaultEmployeeId,
                                             Through = request.ApprovedLastWorkingDay.Value,
                                             ReviewReference = "Reviewed annual entitlement",
                                             OshWorkerCategory = OshWorkerCategory.Standard,
                                             ApprovedOshRounding =
                                                 StatutoryEarnedLeaveRounding.KeepFractionToTwoDecimals
                                         });
                grant.StatusCode.ShouldBe(HttpStatusCode.Conflict);
                await ExecuteDbContextAsync(async db => (await db.StatutoryLeaveLots.CountAsync()).ShouldBe(1));

                var fact = await ExecuteDbContextAsync(async db => await db.EarnedLeaveDayFacts
                                                                           .OrderBy(f => f.Date)
                                                                           .FirstAsync(
                                                                               TestContext.Current.CancellationToken));
                var (revision, _) = await CreateIdempotentClient(fact.xmin.ToString())
                                        .POSTAsync<ReviewEarnedLeaveDayEndpoint, ReviewEarnedLeaveDayRequest,
                                            EmptyResponse>(
                                            new()
                                            {
                                                EmployeeId = DefaultEmployeeId, Date = fact.Date,
                                                Kind = OshEarnedLeaveDayKind.Neither,
                                                Evidence = "Corrected statutory day register"
                                            });
                revision.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            }
        }
        var input = new CreatePayrollRunRequest
        {
            BranchId = DefaultBranchId, RunType = PayrollRunType.FullAndFinalSettlement,
            PayPeriodStart = Today, PayPeriodEnd = Today.AddDays(15), PayDate = Today.AddDays(16),
            StatutoryLeaveCashouts = statutoryQuote == null ? [] : [new(statutoryQuote.Id, "0")],
            FnfEmployeeDetails =
            [
                new()
                {
                    EmployeeId = DefaultEmployeeId, RequiredNoticeDays = 0, NoticeDaysServed = 0,
                    ActiveLeaveBalance = organizationBenefits || statutory ? 99m : 0m
                }
            ]
        };

        if (statutoryQuote != null)
        {
            var (stale, _) = await CreateIdempotentClient()
                                 .POSTAsync<CreatePayrollRunEndpoint, CreatePayrollRunRequest, EmptyResponse>(input);
            stale.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
            input.StatutoryLeaveCashouts = [new(statutoryQuote.Id, statutoryQuote.ConcurrencyToken)];
        }

        if (eligibleAtExit)
        {
            await ExecuteDbContextAsync(async db =>
            {
                var lot = await db.StatutoryLeaveLots.SingleAsync();
                lot.RemainingDays += 0.25m;
                await db.SaveChangesAsync();
            });
            var (incomplete, _) = await CreateIdempotentClient()
                                      .POSTAsync<CreatePayrollRunEndpoint, CreatePayrollRunRequest, EmptyResponse>(
                                          input);
            incomplete.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await FindEntityAsync<StatutoryLeaveCashout>(statutoryQuote!.Id))!.State
                                                                               .ShouldBe(
                                                                                   StatutoryLeaveCashoutState.Approved);
            await ExecuteDbContextAsync(async db =>
            {
                var lot = await db.StatutoryLeaveLots.SingleAsync();
                lot.RemainingDays -= 0.25m;
                await db.SaveChangesAsync();
            });
        }
        var (created, run) = await CreateIdempotentClient()
                                 .POSTAsync<CreatePayrollRunEndpoint, CreatePayrollRunRequest, PayrollRunResponse>(
                                     input);
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var slip = await ExecuteDbContextAsync(async db
                       => await db.PaySlips.AsNoTracking().Include(p => p.LineItems)
                                  .SingleAsync(p => p.PayrollRunId == run.Id));
        slip.EmployeeSeparationId.ShouldBe(request.EmployeeSeparationId);
        slip.LineItems.Where(l => l.ComponentName == "Notice Pay Recovery").Sum(l => l.Amount)
            .ShouldBe(waive ? 0 : 25000);

        if (statutory)
        {
            slip.LineItems.Single(l => l.ComponentName == "Statutory Leave Encashment").Amount
                .ShouldBe(statutoryDays * 1000m);
            slip.LineItems.ShouldNotContain(l => l.ComponentName == "Leave Encashment");
        }

        if (organizationBenefits)
        {
            slip.LineItems.Single(l => l.ComponentName == "Leave Encashment").Amount.ShouldBe(5000m);
            await ExecuteDbContextAsync(async db =>
            {
                var snapshot = await db.OrganizationLeaveEncashmentSnapshots.SingleAsync();
                snapshot.Days.ShouldBe(3m);
                snapshot.MonthlyBasic.ShouldBe(50000m);
                snapshot.State.ShouldBe(OrganizationLeaveEncashmentState.Reserved);
                (await db.LeaveBalances.SingleAsync()).PendingDays.ShouldBe(3m);
            });
        }
        var (regenerated, _) = await CreateIdempotentClient(slip.xmin.ToString())
                                   .POSTAsync<RegeneratePayslipEndpoint, RegeneratePayslipRequest, EmptyResponse>(
                                       new()
                                       {
                                           Id = slip.Id,
                                           FnfEmployeeDetails = new()
                                           {
                                               EmployeeId = DefaultEmployeeId, RequiredNoticeDays = 999,
                                               NoticeDaysServed = 0,
                                               ActiveLeaveBalance = organizationBenefits || statutory ? 88m : 0m
                                           }
                                       });
        regenerated.StatusCode.ShouldBe(HttpStatusCode.OK, await regenerated.Content.ReadAsStringAsync());
        await ExecuteDbContextAsync(async db =>
        {
            var recovery = await db.PaySlipLineItems.AsNoTracking()
                                   .Where(l => l.PaySlipId == slip.Id && l.ComponentName == "Notice Pay Recovery")
                                   .SumAsync(l => l.Amount);
            recovery.ShouldBe(waive ? 0 : 25000);

            if (organizationBenefits)
            {
                (await db.PaySlipLineItems.AsNoTracking()
                         .Where(l => l.PaySlipId == slip.Id && l.ComponentName == "Leave Encashment")
                         .SumAsync(l => l.Amount)).ShouldBe(5000m);
            }

            if (statutory)
            {
                (await db.PaySlipLineItems
                         .Where(l => l.PaySlipId == slip.Id && l.ComponentName == "Statutory Leave Encashment")
                         .SumAsync(l => l.Amount)).ShouldBe(statutoryDays * 1000m);
            }
        });
        input.PayPeriodStart = Today.AddDays(16);
        input.PayPeriodEnd = Today.AddDays(20);
        input.PayDate = Today.AddDays(21);

        if (statutoryQuote != null)
        {
            var attached = (await FindEntityAsync<StatutoryLeaveCashout>(statutoryQuote.Id))!;
            input.StatutoryLeaveCashouts = [new(attached.Id, attached.xmin.ToString())];
        }
        var (duplicate, _) = await CreateIdempotentClient()
                                 .POSTAsync<CreatePayrollRunEndpoint, CreatePayrollRunRequest, EmptyResponse>(input);
        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var freshRun = (await FindEntityAsync<PayrollRun>(run.Id))!;

        if (organizationBenefits || statutory)
        {
            var (finalized, _) = await CreateIdempotentClient(freshRun.xmin.ToString())
                                     .POSTAsync<FinalizePayrollRunEndpoint, FinalizePayrollRunRequest, EmptyResponse>(
                                         new() { Id = run.Id });
            finalized.StatusCode.ShouldBe(HttpStatusCode.OK, await finalized.Content.ReadAsStringAsync());
            await ExecuteDbContextAsync(async db =>
            {
                var balance = await db.LeaveBalances.SingleAsync();
                balance.PendingDays.ShouldBe(0m);
                balance.Balance.ShouldBe(0m);

                if (organizationBenefits)
                {
                    (await db.OrganizationLeaveEncashmentSnapshots.SingleAsync()).State
                        .ShouldBe(OrganizationLeaveEncashmentState.Consumed);
                }
                else
                    (await db.StatutoryLeaveCashouts.SingleAsync()).State.ShouldBe(StatutoryLeaveCashoutState.Consumed);
                (await db.LeaveTransactions.SingleAsync()).Change.ShouldBe(statutory ? -0.5m : -3m);
            });
            freshRun = (await FindEntityAsync<PayrollRun>(run.Id))!;
        }
        var (cancelled, _) = await CreateIdempotentClient(freshRun.xmin.ToString())
                                 .POSTAsync<CancelPayrollRunEndpoint, CancelPayrollRunRequest, EmptyResponse>(
                                     new() { Id = run.Id });
        cancelled.StatusCode.ShouldBe(HttpStatusCode.OK);

        if (organizationBenefits || statutory)
        {
            await ExecuteDbContextAsync(async db =>
            {
                var balance = await db.LeaveBalances.SingleAsync();
                balance.PendingDays.ShouldBe(0m);
                balance.Balance.ShouldBe(statutory ? 0.5m : 3m);

                if (organizationBenefits)
                {
                    (await db.OrganizationLeaveEncashmentSnapshots.SingleAsync()).State
                        .ShouldBe(OrganizationLeaveEncashmentState.Released);
                }
                else
                    (await db.StatutoryLeaveCashouts.SingleAsync()).State.ShouldBe(StatutoryLeaveCashoutState.Released);
                (await db.LeaveTransactions.CountAsync()).ShouldBe(2);
                (await db.LeaveTransactions.SumAsync(t => t.Change)).ShouldBe(0m);
            });
        }

        if (statutory)
            return;

        var (withdraw, _) = await CreateIdempotentClient(request.ConcurrencyToken)
                                .POSTAsync<WithdrawMyResignationEndpoint, WithdrawMyResignationRequest, EmptyResponse>(
                                    new() { Id = request.Id });
        withdraw.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}