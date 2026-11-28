using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll;

[CollectionDefinition(nameof(PayrollArrearsTestCollection), DisableParallelization = true)]
public sealed class PayrollArrearsTestCollection;

public abstract class PayrollArrearsTestBase(SeyalAppFixture app) : SeyalTestBase(app)
{
    protected static readonly DateOnly ArrearsPeriodStart = new(2035, 4, 1);
    protected static readonly DateOnly ArrearsPeriodEnd = new(2035, 4, 30);

    protected async Task<Guid> SeedOvertimeAsync(bool branchDisabled = false)
    {
        return await ExecuteDbContextAsync(async db =>
        {
            db.PaySchedules.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    WorkingDaysCalculationType = WorkingDaysCalculationType.FixedWorkingDaysPerMonth,
                    FixedWorkingDays = 30
                });
            db.AttendancePolicies.Add(new() { OrganizationId = DefaultOrganizationId, FullDayHours = 8 });
            db.OvertimePolicies.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, IsEnabled = true,
                    CompensationType = OvertimeCompensationType.Monetary, PayoutMultiplier = 2,
                    MaxOvertimeHoursPerMonth = 3
                });

            if (branchDisabled)
            {
                db.OvertimePolicies.Add(
                    new() { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, IsEnabled = false });
            }
            var basic = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = "Basic", EarningType = EarningType.Basic,
                Status = ComponentStatus.Active, IsProRata = true
            };
            db.EarningComponents.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, DisplayName = "Overtime",
                    EarningType = EarningType.Overtime,
                    Status = ComponentStatus.Active, IsVariable = true
                });
            var salary = new Salary
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EffectiveFrom = ArrearsPeriodStart, AnnualCtc = 288000,
                Earnings =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EarningComponent = basic,
                        CalculationType = ComponentValueType.FlatAmount, Value = 24000
                    }
                ]
            };
            db.Salaries.Add(salary);

            // Mandatory holidays make these dates independent of the branch's default work week.
            foreach (var date in new[] { ArrearsPeriodStart.AddDays(1), ArrearsPeriodStart.AddDays(2) })
            {
                db.PublicHolidays.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Date = date,
                        Name = "OT holiday", Type = PublicHolidayType.Mandatory
                    });
                db.TimeSheets.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = date,
                        Status = AttendanceStatus.WorkFromHome, HoursObserved = 2
                    });
            }
            await db.SaveChangesAsync();

            return salary.Id;
        });
    }

    protected async Task AssertOvertimeAsync(Guid slipId, decimal expected)
    {
        await ExecuteDbContextAsync(async db =>
        {
            var slip = await db.PaySlips.AsNoTracking().Include(p => p.LineItems).SingleAsync(p => p.Id == slipId);
            var overtime = slip.LineItems.Where(l => l.ComponentName == "Overtime").ToList();
            overtime.Sum(l => l.Amount).ShouldBe(expected);
            slip.GrossPay.ShouldBe(24000 + expected);
            slip.NetPay.ShouldBe(24000 + expected);
            var allocations = await db.PayslipBranchAllocations.AsNoTracking()
                                      .Where(a => a.PaySlipId == slipId).ToListAsync();
            allocations.Where(a => overtime.Select(l => l.Id).Contains(a.PaySlipLineItemId))
                       .Sum(a => a.Amount).ShouldBe(expected);
            allocations.All(a => a.BranchId == DefaultBranchId).ShouldBeTrue();
            (await db.PayrollAdjustments.CountAsync()).ShouldBe(0);
            (await db.LeaveTransactions.CountAsync(l
                 => l.EmployeeId == DefaultEmployeeId && l.LeaveType == LeaveType.CompOff)).ShouldBe(0);
        });
    }

    protected async Task<Guid> SeedRetroactiveRevisionAsync()
    {
        return await ExecuteDbContextAsync(async db =>
        {
            db.PaySchedules.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, PayScheduleType = PayScheduleType.Monthly,
                    WorkingDaysCalculationType = WorkingDaysCalculationType.FixedWorkingDaysPerMonth,
                    FixedWorkingDays = 30
                });
            var earning = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = "Basic", EarningType = EarningType.Basic,
                Status = ComponentStatus.Active, IsProRata = true
            };
            var deduction = new DeductionComponent
            {
                OrganizationId = DefaultOrganizationId, DeductionName = "Loan", Status = ComponentStatus.Active
            };
            db.EarningComponents.Add(earning);
            db.DeductionComponents.Add(deduction);
            var salary = new Salary
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EffectiveFrom = ArrearsPeriodStart.AddMonths(-1), AnnualCtc = 144000m,
                Earnings =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EarningComponent = earning,
                        CalculationType = ComponentValueType.FlatAmount, Value = 12000m
                    }
                ],
                Deductions =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, DeductionComponent = deduction, Value = 600m
                    }
                ]
            };
            db.Salaries.Add(salary);
            var revision = new SalaryRevision
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EffectiveFrom = salary.EffectiveFrom, PayoutMonth = ArrearsPeriodStart,
                RevisionStatus = RevisionStatus.Approved, PreviousCtc = 120000m, RevisedCtc = 144000m,
                Components =
                [
                    new() { ComponentId = earning.Id, ComponentType = PayslipLineItemType.Earning, Value = 12000m },
                    new() { ComponentId = deduction.Id, ComponentType = PayslipLineItemType.Deduction, Value = 600m }
                ]
            };

            // Catalog entries excluded by status or soft deletion must not generate arrears.
            foreach (var deleted in new[] { false, true })
            {
                var excludedEarning = new EarningComponent
                {
                    OrganizationId = DefaultOrganizationId, DisplayName = "Excluded earning " + deleted,
                    Status = deleted ? ComponentStatus.Active : ComponentStatus.Inactive,
                    DeletedAt = deleted ? new DateTime(2035, 3, 1, 0, 0, 0, DateTimeKind.Utc) : null
                };
                var excludedDeduction = new DeductionComponent
                {
                    OrganizationId = DefaultOrganizationId, DeductionName = "Excluded deduction " + deleted,
                    Status = deleted ? ComponentStatus.Active : ComponentStatus.Inactive,
                    DeletedAt = excludedEarning.DeletedAt
                };
                db.EarningComponents.Add(excludedEarning);
                db.DeductionComponents.Add(excludedDeduction);
                revision.Components.Add(
                    new()
                    {
                        ComponentId = excludedEarning.Id, ComponentType = PayslipLineItemType.Earning, Value = 900m
                    });
                revision.Components.Add(
                    new()
                    {
                        ComponentId = excludedDeduction.Id, ComponentType = PayslipLineItemType.Deduction, Value = 900m
                    });
            }
            db.SalaryRevisions.Add(revision);
            db.PaySlips.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Salary = salary,
                    Status = PayslipStatus.Paid, PayPeriodStart = ArrearsPeriodStart.AddMonths(-1),
                    PayPeriodEnd = ArrearsPeriodStart.AddDays(-1), AppliedDivisor = 30, TotalLopDays = 15,
                    GrossPay = 5000m, TotalDeductions = 500m, NetPay = 4500m,
                    LineItems =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, ReferenceComponentId = earning.Id,
                            ComponentName = "Basic", ComponentType = PayslipLineItemType.Earning, Amount = 5000m
                        },
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, ReferenceComponentId = deduction.Id,
                            ComponentName = "Loan", ComponentType = PayslipLineItemType.Deduction, Amount = 500m
                        }
                    ]
                });
            await db.SaveChangesAsync();

            return salary.Id;
        });
    }

    protected async Task AssertRetroactiveArrearsAsync(Guid payslipId)
    {
        var slip = await ExecuteDbContextAsync(db => db.PaySlips.AsNoTracking()
                                                       .Include(p => p.LineItems).SingleAsync(p => p.Id == payslipId));
        var arrears = slip.LineItems.Where(l => l.IsArrears).OrderBy(l => l.ComponentName).ToList();
        arrears.Count.ShouldBe(2);
        arrears[0].ComponentName.ShouldBe("Arrears - Basic");
        arrears[0].Amount.ShouldBe(1000m); // 12000 * (30 - 15) / 30 - 5000
        arrears[1].ComponentName.ShouldBe("Arrears - Loan");
        arrears[1].Amount.ShouldBe(100m);
        slip.GrossPay.ShouldBe(13000m);
        slip.TotalDeductions.ShouldBe(700m);
        slip.NetPay.ShouldBe(12300m);
    }
}