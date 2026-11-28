using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Runs;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Runs;

[Collection(nameof(PayrollArrearsTestCollection))]
public class CreatePayrollRunTests(SeyalAppFixture app) : PayrollArrearsTestBase(app)
{
    [Theory, InlineData(false, 600), InlineData(true, 0)]
    public async Task CreatePayrollRun_Overtime_RespectsMonthlyCapAndBranchOverride(bool branchDisabled,
        decimal expected)
    {
        await SeedOvertimeAsync(branchDisabled);
        var client = CreateIdempotentClient();
        var (rsp, res) = await client.POSTAsync<CreatePayrollRunEndpoint, CreatePayrollRunRequest, PayrollRunResponse>(
                             new()
                             {
                                 BranchId = DefaultBranchId, PayPeriodStart = ArrearsPeriodStart,
                                 PayPeriodEnd = ArrearsPeriodEnd, PayDate = ArrearsPeriodEnd
                             });
        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        var slipId = await ExecuteDbContextAsync(db => db.PaySlips.AsNoTracking()
                                                         .Where(p => p.PayrollRunId == res.Id &&
                                                                     p.EmployeeId == DefaultEmployeeId)
                                                         .Select(p => p.Id).SingleAsync());
        await AssertOvertimeAsync(slipId, expected);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task CreatePayrollRun_RetroactiveRevision_UsesPayDateMonth(bool scheduledMonth)
    {
        await SeedRetroactiveRevisionAsync();
        var client = CreateIdempotentClient();
        var (rsp, res) = await client.POSTAsync<CreatePayrollRunEndpoint, CreatePayrollRunRequest, PayrollRunResponse>(
                             new()
                             {
                                 BranchId = DefaultBranchId,
                                 PayPeriodStart = ArrearsPeriodStart,
                                 PayPeriodEnd = ArrearsPeriodEnd.AddDays(-1),
                                 PayDate = scheduledMonth ? ArrearsPeriodEnd : ArrearsPeriodEnd.AddDays(1)
                             });

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        var slip = await ExecuteDbContextAsync(db => db.PaySlips.AsNoTracking().Include(p => p.LineItems)
                                                       .SingleAsync(p
                                                           => p.PayrollRunId == res.Id &&
                                                              p.EmployeeId == DefaultEmployeeId));

        if (scheduledMonth)
        {
            var arrears = slip.LineItems.Where(l => l.IsArrears).ToList();
            arrears.Count.ShouldBe(2);
            arrears.Single(l => l.ComponentType == PayslipLineItemType.Earning).Amount.ShouldBe(1000m);
            arrears.Single(l => l.ComponentType == PayslipLineItemType.Deduction).Amount.ShouldBe(100m);
            arrears.ShouldAllBe(l => l.SalaryRevisionId.HasValue);

            var (second, secondRun) = await CreateIdempotentClient()
                                          .POSTAsync<CreatePayrollRunEndpoint, CreatePayrollRunRequest,
                                              PayrollRunResponse>(
                                              new()
                                              {
                                                  BranchId = DefaultBranchId,
                                                  PayPeriodStart = ArrearsPeriodEnd,
                                                  PayPeriodEnd = ArrearsPeriodEnd,
                                                  PayDate = ArrearsPeriodEnd
                                              });
            second.StatusCode.ShouldBe(HttpStatusCode.Created);
            var repeat = await ExecuteDbContextAsync(db
                             => db.PaySlipLineItems.AnyAsync(l
                                 => l.PaySlip.PayrollRunId == secondRun.Id && l.SalaryRevisionId.HasValue));
            repeat.ShouldBeFalse();
        }
        else
        {
            slip.LineItems.ShouldNotContain(l => l.IsArrears);
            slip.LineItems.ShouldContain(l => l.ComponentName == "Basic" && l.Amount > 0m);
        }
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task CreatePayrollRun_ValidPeriod_PersistsSelectedSchedule(bool multipleSchedules)
    {
        var periodStart = new DateOnly(2035, 1, 1);
        var periodEnd = new DateOnly(2035, 1, 31);
        var payDate = new DateOnly(2035, 1, 31);

        await ExecuteDbContextAsync(async db =>
        {
            // Ensure a PaySchedule exists for the engine
            if (!await db.PaySchedules.AnyAsync(p => p.OrganizationId == DefaultOrganizationId))
            {
                db.PaySchedules.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId,
                        PayScheduleType = PayScheduleType.Monthly,
                        WorkingDaysCalculationType = WorkingDaysCalculationType.FixedWorkingDaysPerMonth,
                        FixedWorkingDays = 30
                    });
            }

            var basicComp = await db.EarningComponents.FirstOrDefaultAsync(c =>
                                c.OrganizationId == DefaultOrganizationId && c.EarningType == EarningType.Basic);

            if (basicComp == null)
            {
                basicComp = new()
                {
                    OrganizationId = DefaultOrganizationId, DisplayName = "Basic", EarningType = EarningType.Basic,
                    Status = ComponentStatus.Active, ValueType = ComponentValueType.FlatAmount
                };
                db.EarningComponents.Add(basicComp);
            }

            // Assign the salary to DefaultEmployee (so the engine doesn't fail on missing configs)
            var salary = new Salary
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EffectiveFrom = periodStart.AddDays(-10),
                AnnualCtc = 120000m
            };
            db.Salaries.Add(salary);
            await db.SaveChangesAsync();

            db.SalaryEarnings.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, SalaryId = salary.Id, EarningComponentId = basicComp.Id,
                    CalculationType = ComponentValueType.FlatAmount, Value = 10000m // Monthly Basic
                });
            await db.SaveChangesAsync();
        });

        var req = new CreatePayrollRunRequest
        {
            BranchId = DefaultBranchId,
            RunType = PayrollRunType.Regular,
            PayPeriodStart = periodStart,
            PayPeriodEnd = periodEnd,
            PayDate = payDate
        };

        var expectedScheduleId = await ExecuteDbContextAsync(async db =>
        {
            if (!multipleSchedules)
            {
                return await db.PaySchedules.Where(p => p.OrganizationId == DefaultOrganizationId).Select(p => p.Id)
                               .SingleAsync();
            }

            var schedule = new PaySchedule
            {
                OrganizationId = DefaultOrganizationId,
                WorkingDaysCalculationType = WorkingDaysCalculationType.FixedWorkingDaysPerMonth,
                FixedWorkingDays = 25
            };
            db.PaySchedules.Add(schedule);
            await db.SaveChangesAsync();

            return schedule.Id;
        });

        if (multipleSchedules)
        {
            var (ambiguous, _) = await CreateIdempotentClient()
                                     .POSTAsync<CreatePayrollRunEndpoint, CreatePayrollRunRequest, EmptyResponse>(req);
            ambiguous.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await ambiguous.Content.ReadAsStringAsync()).ShouldContain("PayScheduleId is required");
            req.PayScheduleId = expectedScheduleId;
        }

        var client = CreateIdempotentClient();
        var (rsp, res) =
            await client.POSTAsync<CreatePayrollRunEndpoint, CreatePayrollRunRequest, PayrollRunResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Status.ShouldBe(PayrollRunStatus.Draft);
        res.TotalEmployeesProcessed.ShouldBeGreaterThanOrEqualTo(1);

        // Assert that calculation engine executed and returned non-zero gross pay
        res.TotalGrossPay.ShouldBeGreaterThan(0m);
        res.TotalNetPay.ShouldBeGreaterThan(0m);

        var runInDb = await FindEntityAsync<PayrollRun>(res.Id);
        runInDb.ShouldNotBeNull();
        res.PayScheduleId.ShouldBe(expectedScheduleId);
        runInDb.PayScheduleId.ShouldBe(expectedScheduleId);
    }

    [Fact]
    public async Task CreatePayrollRun_OverlappingPeriod_ReturnsBadRequest()
    {
        await ExecuteDbContextAsync(async db =>
        {
            // Create an existing run for February 2035
            db.PayrollRuns.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Status = PayrollRunStatus.Draft,
                    PayrollType = PayrollRunType.Regular,
                    PayPeriodStart = new(2035, 2, 1), PayPeriodEnd = new(2035, 2, 28)
                });
            await db.SaveChangesAsync();
        });

        var req = new CreatePayrollRunRequest
        {
            BranchId = DefaultBranchId,
            RunType = PayrollRunType.Regular,
            PayPeriodStart = new(2035, 2, 15), // Overlaps existing run
            PayPeriodEnd = new(2035, 3, 15),
            PayDate = new(2035, 3, 15)
        };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.POSTAsync<CreatePayrollRunEndpoint, CreatePayrollRunRequest, EmptyResponse>(req);

        // Custom validation throws default 400 for overlap
        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("overlapping the requested dates");
    }

    [Fact]
    public async Task CreatePayrollRun_DeferredMidMonthJoiner_SkipsEmployee()
    {
        var periodStart = new DateOnly(2035, 3, 1);
        var periodEnd = new DateOnly(2035, 3, 31);

        await ExecuteDbContextAsync(async db =>
        {
            var emp = await db.Employees.FirstAsync(e => e.Id == DefaultEmployeeId);
            emp.JoinedAt = new(2035, 3, 20);

            if (!await db.PaySchedules.AnyAsync(p => p.OrganizationId == DefaultOrganizationId))
            {
                db.PaySchedules.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId,
                        PayScheduleType = PayScheduleType.Monthly,
                        WorkingDaysCalculationType = WorkingDaysCalculationType.FixedWorkingDaysPerMonth,
                        FixedWorkingDays = 30,
                        MidMonthJoinBehavior = MidMonthJoinBehavior.DeferToNextCycle,
                        DeferralCutoffDay = 15 // Joins on 20th, so after 15th => Defer
                    });
            }
            else
            {
                var schedule = await db.PaySchedules.FirstAsync(p => p.OrganizationId == DefaultOrganizationId);
                schedule.MidMonthJoinBehavior = MidMonthJoinBehavior.DeferToNextCycle;
                schedule.DeferralCutoffDay = 15;
            }

            await db.SaveChangesAsync();
        });

        var req = new CreatePayrollRunRequest
        {
            BranchId = DefaultBranchId,
            RunType = PayrollRunType.Regular,
            PayPeriodStart = periodStart,
            PayPeriodEnd = periodEnd,
            PayDate = periodEnd
        };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.POSTAsync<CreatePayrollRunEndpoint, CreatePayrollRunRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("No eligible active (or FNF) employees found");
    }

    [Fact]
    public async Task CreatePayrollRun_MidMonthJoiner_ExpectedActiveDaysLogic()
    {
        var periodStart = new DateOnly(2035, 4, 1);
        var periodEnd = new DateOnly(2035, 4, 30);

        await ExecuteDbContextAsync(async db =>
        {
            // Joins on April 11th. Expected days = 30 - 11 + 1 = 20 days.
            var emp = await db.Employees.FirstAsync(e => e.Id == DefaultEmployeeId);
            emp.JoinedAt = new(2035, 4, 11);

            if (!await db.PaySchedules.AnyAsync(p => p.OrganizationId == DefaultOrganizationId))
            {
                db.PaySchedules.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId,
                        PayScheduleType = PayScheduleType.Monthly,
                        WorkingDaysCalculationType = WorkingDaysCalculationType.FixedWorkingDaysPerMonth,
                        FixedWorkingDays = 30,
                        MidMonthJoinBehavior = MidMonthJoinBehavior.ProcessInCurrentCycle
                    });
            }
            else
            {
                var schedule = await db.PaySchedules.FirstAsync(p => p.OrganizationId == DefaultOrganizationId);
                schedule.MidMonthJoinBehavior = MidMonthJoinBehavior.ProcessInCurrentCycle;
            }

            var basicComp = await db.EarningComponents.FirstOrDefaultAsync(c =>
                                c.OrganizationId == DefaultOrganizationId && c.EarningType == EarningType.Basic);

            if (basicComp == null)
            {
                basicComp = new()
                {
                    OrganizationId = DefaultOrganizationId, DisplayName = "Basic", EarningType = EarningType.Basic,
                    Status = ComponentStatus.Active, ValueType = ComponentValueType.FlatAmount,
                    IsProRata = true
                };
                db.EarningComponents.Add(basicComp);
            }

            var salary = new Salary
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EffectiveFrom = new(2035, 4, 11),
                AnnualCtc = 120000m
            };
            db.Salaries.Add(salary);
            await db.SaveChangesAsync();

            db.SalaryEarnings.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, SalaryId = salary.Id, EarningComponentId = basicComp.Id,
                    CalculationType = ComponentValueType.FlatAmount, Value = 10000m // Monthly Basic
                });
            await db.SaveChangesAsync();
        });

        var req = new CreatePayrollRunRequest
        {
            BranchId = DefaultBranchId,
            RunType = PayrollRunType.Regular,
            PayPeriodStart = periodStart,
            PayPeriodEnd = periodEnd,
            PayDate = periodEnd
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.POSTAsync<CreatePayrollRunEndpoint, CreatePayrollRunRequest, PayrollRunResponse>(req);

        rsp.IsSuccessStatusCode.ShouldBeTrue();
        res.ShouldNotBeNull();
        res!.TotalEmployeesProcessed.ShouldBe(1);

        // Assert that calculation engine executed with prorated values
        var payslip = await ExecuteDbContextAsync(async db =>
                          await db.PaySlips.AsNoTracking()
                                  .FirstOrDefaultAsync(p
                                      => p.EmployeeId == DefaultEmployeeId && p.PayrollRunId == res.Id));

        payslip.ShouldNotBeNull();
        Math.Round(payslip.GrossPay, 2).ShouldBe(6666.67m);
    }

    [Fact]
    public async Task CreatePayrollRun_FebruaryCutoff31_DoesNotCrash()
    {
        var periodStart = new DateOnly(2035, 2, 1);
        var periodEnd = new DateOnly(2035, 2, 28);

        await ExecuteDbContextAsync(async db =>
        {
            var emp = await db.Employees.FirstAsync(e => e.Id == DefaultEmployeeId);
            emp.JoinedAt = new(2035, 2, 20);

            if (!await db.PaySchedules.AnyAsync(p => p.OrganizationId == DefaultOrganizationId))
            {
                db.PaySchedules.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId,
                        PayScheduleType = PayScheduleType.Monthly,
                        WorkingDaysCalculationType = WorkingDaysCalculationType.FixedWorkingDaysPerMonth,
                        FixedWorkingDays = 30,
                        MidMonthJoinBehavior = MidMonthJoinBehavior.DeferToNextCycle,
                        DeferralCutoffDay = 31 // The bug condition
                    });
            }
            else
            {
                var schedule = await db.PaySchedules.FirstAsync(p => p.OrganizationId == DefaultOrganizationId);
                schedule.MidMonthJoinBehavior = MidMonthJoinBehavior.DeferToNextCycle;
                schedule.DeferralCutoffDay = 31;
            }

            await db.SaveChangesAsync();
        });

        var req = new CreatePayrollRunRequest
        {
            BranchId = DefaultBranchId,
            RunType = PayrollRunType.Regular,
            PayPeriodStart = periodStart,
            PayPeriodEnd = periodEnd,
            PayDate = periodEnd
        };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.POSTAsync<CreatePayrollRunEndpoint, CreatePayrollRunRequest, EmptyResponse>(req);

        // It should gracefully process the employee (not defer them) and fail due to missing salary config, rather than crashing with 500
        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("No active salary configuration found");
    }

    [Fact]
    public async Task CreatePayrollRun_DeferredMidMonthJoiner_ArrearsStatutoryDeductionsApplied()
    {
        var periodStart = new DateOnly(2035, 5, 1);
        var periodEnd = new DateOnly(2035, 5, 31);

        await ExecuteDbContextAsync(async db =>
        {
            var emp = await db.Employees.FirstAsync(e => e.Id == DefaultEmployeeId);
            emp.JoinedAt = new(2035, 4, 20); // 11 days in April

            if (!await db.PaySchedules.AnyAsync(p => p.OrganizationId == DefaultOrganizationId))
            {
                db.PaySchedules.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId,
                        PayScheduleType = PayScheduleType.Monthly,
                        WorkingDaysCalculationType = WorkingDaysCalculationType.FixedWorkingDaysPerMonth,
                        FixedWorkingDays = 30,
                        MidMonthJoinBehavior = MidMonthJoinBehavior.DeferToNextCycle,
                        DeferralCutoffDay = 15
                    });
            }
            else
            {
                var schedule = await db.PaySchedules.FirstAsync(p => p.OrganizationId == DefaultOrganizationId);
                schedule.MidMonthJoinBehavior = MidMonthJoinBehavior.DeferToNextCycle;
                schedule.DeferralCutoffDay = 15;
            }

            var basicComp = await db.EarningComponents.FirstOrDefaultAsync(c =>
                                c.OrganizationId == DefaultOrganizationId && c.EarningType == EarningType.Basic);

            if (basicComp == null)
            {
                basicComp = new()
                {
                    OrganizationId = DefaultOrganizationId, DisplayName = "Basic", EarningType = EarningType.Basic,
                    Status = ComponentStatus.Active, ValueType = ComponentValueType.FlatAmount,
                    IsProRata = true, IsIncludedInEpf = true
                };
                db.EarningComponents.Add(basicComp);
            }
            else
            {
                basicComp.IsProRata = true;
                basicComp.IsIncludedInEpf = true;
            }

            // EpfConfiguration
            var epfConfig =
                await db.EpfConfigurations.FirstOrDefaultAsync(e => e.OrganizationId == DefaultOrganizationId);

            if (epfConfig == null)
            {
                db.EpfConfigurations.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId,
                        RegistrationNumber = "EPF-12345",
                        EpfEmployeeContributionRate = 12.0m,
                        EpfEmployerContributionRate = 3.67m,
                        EpsEmployerContributionRate = 8.33m,
                        IsActive = true
                    });
            }
            else
            {
                epfConfig.IsActive = true;
                epfConfig.EpfEmployeeContributionRate = 12.0m;
            }

            var salary = new Salary
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EffectiveFrom = new(2035, 4, 20),
                AnnualCtc = 120000m
            };
            db.Salaries.Add(salary);
            await db.SaveChangesAsync();

            db.SalaryEarnings.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, SalaryId = salary.Id, EarningComponentId = basicComp.Id,
                    CalculationType = ComponentValueType.FlatAmount, Value = 5000m // Monthly Basic
                });
            await db.SaveChangesAsync();
        });

        var req = new CreatePayrollRunRequest
        {
            BranchId = DefaultBranchId,
            RunType = PayrollRunType.Regular,
            PayPeriodStart = periodStart,
            PayPeriodEnd = periodEnd,
            PayDate = periodEnd
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.POSTAsync<CreatePayrollRunEndpoint, CreatePayrollRunRequest, PayrollRunResponse>(req);

        rsp.IsSuccessStatusCode.ShouldBeTrue();
        res.ShouldNotBeNull();
        res.TotalEmployeesProcessed.ShouldBe(1);

        var payslip = await ExecuteDbContextAsync(async db =>
                          await db.PaySlips.AsNoTracking()
                                  .Include(p => p.LineItems)
                                  .FirstOrDefaultAsync(p
                                      => p.EmployeeId == DefaultEmployeeId && p.PayrollRunId == res.Id));

        payslip.ShouldNotBeNull();

        // Regular Basic = 5000.00 * (31/30) = 5166.67
        // Arrears - Basic = 5000 / 30 * 11 = 1833.33
        // Total Gross = 7000.00
        // EPF Employee Contribution = 7000.00 * 0.12 = 840.00 (rounded)
        payslip.LineItems.Any(l => l is { ComponentName: "Basic", Amount: 5166.67m }).ShouldBeTrue();
        payslip.LineItems.Any(l => l is { ComponentName: "Arrears - Basic", Amount: 1833.33m }).ShouldBeTrue();

        var epfItem = payslip.LineItems.FirstOrDefault(l => l.ComponentName == "EPF Employee Contribution");
        epfItem.ShouldNotBeNull();
        epfItem.Amount.ShouldBe(840m);
    }
}