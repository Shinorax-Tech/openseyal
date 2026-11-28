using Moq;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Domain.Services.Payroll;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services.Payroll;

public class PayrollCalculationEngineTests
{
    private readonly PayrollCalculationEngine _sut = new(
        new PayrollDependencyGraphBuilder(),
        new ExpressionEvaluatorService(),
        new StatutoryCalculationService(),
        new TdsProjectionService(),
        new ArrearsCalculationService(),
        new FullAndFinalSettlementService(),
        new OvertimeCalculationService());

    [Theory, InlineData(PayrollRunType.Regular, 200), InlineData(PayrollRunType.OffCycle, 0)]
    public void GenerateDraftPaySlip_PartialPeriodOvertime_ConsumesEarlierMonthlyAllowance(PayrollRunType runType,
        decimal expected)
    {
        var ctx = CreateBaseContext(595200);
        ctx.RunType = runType;
        ctx.PayPeriodStart = ctx.PayPeriodStart.AddDays(2);
        var component = new EarningComponent
            { Id = Guid.NewGuid(), DisplayName = "Overtime", EarningType = EarningType.Overtime };
        ctx.ActiveEarningConfigs.Add(component);
        var policy = new OvertimePolicy
        {
            Id = Guid.NewGuid(), IsEnabled = true, CompensationType = OvertimeCompensationType.Monetary,
            PayoutMultiplier = 2, MaxOvertimeHoursPerMonth = 3
        };

        foreach (var date in new[] { ctx.PayPeriodStart.AddDays(-1), ctx.PayPeriodStart })
        {
            ctx.OvertimeDays.Add(
                new()
                {
                    OvertimePolicy = policy, AttendancePolicy = new() { FullDayHours = 8 },
                    TimeSheets = [new() { Date = date, HoursObserved = 10, Status = AttendanceStatus.Present }]
                });
        }
        Assert.Equal(
            expected,
            _sut.GenerateDraftPaySlip(ctx).LineItems.Where(l => l.ReferenceComponentId == component.Id)
                .Sum(l => l.Amount));
    }

    [Fact]
    public void GenerateDraftPaySlip_Overtime_CapsHoursAndIncludesPayInTaxAndStatutoryInputsOnce()
    {
        var ctx = CreateBaseContext(595200); // Basic 24800; hourly rate = 24800 / 31 / 8 = 100.
        ctx.PaidDays = 15;                   // Overtime hourly rate uses the standard basic, independently of LOP.
        ctx.TotalLopDays = 16;
        ctx.EpfConfig!.IsEmployeeRestrictedBasicEnabled = false;
        ctx.EpfConfig.IsEmployerRestrictedBasicEnabled = false;
        var baseline = _sut.GenerateDraftPaySlip(ctx);
        var overtimeComponent = new EarningComponent
        {
            Id = Guid.NewGuid(), DisplayName = "Overtime", EarningType = EarningType.Overtime,
            Status = ComponentStatus.Active, IsIncludedInEpf = true
        };
        ctx.ActiveEarningConfigs.Add(overtimeComponent);
        var policy = new OvertimePolicy
        {
            Id = Guid.NewGuid(), IsEnabled = true, CompensationType = OvertimeCompensationType.Both,
            PayoutMultiplier = 2, MaxOvertimeHoursPerMonth = 3
        };
        var branch = Guid.NewGuid();

        foreach (var date in new[] { ctx.PayPeriodStart.AddDays(1), ctx.PayPeriodStart.AddDays(2) })
        {
            ctx.OvertimeDays.Add(
                new()
                {
                    OvertimePolicy = policy, AttendancePolicy = new() { FullDayHours = 8 },
                    TimeSheets =
                    [
                        new() { Date = date, BranchId = branch, HoursObserved = 10, Status = AttendanceStatus.Present }
                    ]
                });
        }
        ctx.LastFinalizedPayslip = new()
        {
            LineItems =
            [
                new() { ComponentName = "Overtime", ComponentType = PayslipLineItemType.Earning, YtdAmount = 1000 }
            ]
        };
        var tax = new Mock<ITdsProjectionService>();
        var engine = new PayrollCalculationEngine(
            new PayrollDependencyGraphBuilder(),
            new ExpressionEvaluatorService(),
            new StatutoryCalculationService(),
            tax.Object,
            new ArrearsCalculationService(),
            new FullAndFinalSettlementService(),
            new OvertimeCalculationService());
        var slip = engine.GenerateDraftPaySlip(ctx);
        var lines = slip.LineItems.Where(l => l.ReferenceComponentId == overtimeComponent.Id).ToList();
        Assert.Equal(600, lines.Sum(l => l.Amount));
        Assert.Equal(baseline.GrossPay + 600, slip.GrossPay);
        Assert.Equal(
            72,
            slip.LineItems.Single(l => l.ComponentName == "EPF Employee Contribution").Amount -
            baseline.LineItems.Single(l => l.ComponentName == "EPF Employee Contribution").Amount);
        Assert.Equal(1600, lines.Sum(l => l.YtdAmount));
        Assert.All(lines, l => Assert.Equal(branch, l.AttributionBranchId));
        Assert.Equal(
            600,
            engine.GenerateDraftPaySlip(ctx).LineItems.Where(l => l.ReferenceComponentId == overtimeComponent.Id)
                  .Sum(l => l.Amount));
        Assert.Empty(ctx.Adjustments);
        var futurePeriods = 5; // October through March, excluding October.
        tax.Verify(
            t => t.CalculateMonthlyTds(
                It.Is<TdsCalculationContext>(c =>
                    c.ProjectedAnnualGross == 1000 + slip.GrossPay + 49600 * futurePeriods)),
            Times.Exactly(2));
    }

#region Helper Methods for Context Setup

    private static PayrollCalculationContext CreateBaseContext(decimal annualCtc)
    {
        var organizationId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var salaryId = Guid.NewGuid();

        var basicComponent = new EarningComponent
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            DisplayName = "Basic",
            EarningType = EarningType.Basic,
            ValueType = ComponentValueType.FlatAmount,
            IsProRata = true,
            IsIncludedInCtc = true,
            IsIncludedInEpf = true,
            Status = ComponentStatus.Active
        };

        var hraComponent = new EarningComponent
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            DisplayName = "HRA",
            EarningType = EarningType.Hra,
            ValueType = ComponentValueType.FlatAmount,
            IsProRata = true,
            IsIncludedInCtc = true,
            IsIncludedInEpf = false,
            Status = ComponentStatus.Active
        };

        var specialAllowanceComponent = new EarningComponent
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            DisplayName = "Special Allowance",
            EarningType = EarningType.Custom,
            ValueType = ComponentValueType.FlatAmount,
            IsProRata = true,
            IsIncludedInCtc = true,
            IsIncludedInEpf = false,
            Status = ComponentStatus.Active
        };

        var monthlyCtc = annualCtc / 12m;
        var basicAmount = monthlyCtc * 0.50m;
        var hraAmount = basicAmount * 0.50m;
        var specialAllowanceAmount = monthlyCtc - basicAmount - hraAmount;

        var salary = new Salary
        {
            Id = salaryId,
            OrganizationId = organizationId,
            EmployeeId = employeeId,
            AnnualCtc = annualCtc,
            EffectiveFrom = new(2023, 1, 1),
            Earnings =
            [
                new()
                {
                    SalaryId = salaryId,
                    EarningComponentId = basicComponent.Id,
                    EarningComponent = basicComponent,
                    CalculationType = ComponentValueType.FlatAmount,
                    Value = basicAmount
                },
                new()
                {
                    SalaryId = salaryId,
                    EarningComponentId = hraComponent.Id,
                    EarningComponent = hraComponent,
                    CalculationType = ComponentValueType.FlatAmount,
                    Value = hraAmount
                },
                new()
                {
                    SalaryId = salaryId,
                    EarningComponentId = specialAllowanceComponent.Id,
                    EarningComponent = specialAllowanceComponent,
                    CalculationType = ComponentValueType.FlatAmount,
                    Value = specialAllowanceAmount
                }
            ],
            Deductions = []
        };

        var employee = new Employee
        {
            Id = employeeId,
            OrganizationId = organizationId,
            JoinedAt = new(2022, 1, 1),
            DateOfBirth = new(1995, 5, 15),
            Status = EmployeeStatus.Active,
            BankDetails = []
        };

        return new()
        {
            RunType = PayrollRunType.Regular,
            PayPeriodStart = new(2023, 10, 1),
            PayPeriodEnd = new(2023, 10, 31),
            Employee = employee,
            PaySchedule = new() { PayScheduleType = PayScheduleType.Monthly },
            ActiveSalary = salary,
            ActualDaysInMonth = 31,
            TotalLopDays = 0m,
            PaidDays = 31m,
            EpfConfig = new()
            {
                IsActive = true,
                IsEmployeeRestrictedBasicEnabled = true,
                IsEmployerRestrictedBasicEnabled = true,
                CanProRateRestrictedBasic = true,
                EpfEmployeeContributionRate = 12.0m,
                EpfEmployerContributionRate = 3.67m,
                EpsEmployerContributionRate = 8.33m
            },
            PtConfig = new()
            {
                IsProfessionalTaxSupported = true,
                Slabs =
                [
                    new()
                    {
                        StartAmount = 15000m,
                        EndAmount = 500000m,
                        PayAmount = 200m
                    }
                ]
            },
            ActiveTaxDeclaration = new()
            {
                TaxRegime = TaxRegime.India_New_2026,
                Items = []
            }
        };
    }

#endregion

#region 1. Standard Monthly Payroll Run

    [Fact]
    public void GenerateDraftPaySlip_StandardMonthlyRun_CalculatesCorrectGrossAndDeductions()
    {
        // Arrange
        var ctx = CreateBaseContext(600000m); // ₹50,000 monthly CTC

        // Act
        var payslip = _sut.GenerateDraftPaySlip(ctx);

        // Assert
        Assert.Equal(50000m, payslip.GrossPay);

        // EPF EE: 12% on 15,000 capped basic = 1,800
        var epfItem = payslip.LineItems.FirstOrDefault(l => l.ComponentName == "EPF Employee Contribution");
        Assert.NotNull(epfItem);
        Assert.Equal(1800m, epfItem.Amount);

        // Professional Tax = 200
        var ptItem = payslip.LineItems.FirstOrDefault(l => l.ComponentName == "Professional Tax");
        Assert.NotNull(ptItem);
        Assert.Equal(200m, ptItem.Amount);

        // Deductions = 1800 + 200 = 2000
        Assert.Equal(2000m, payslip.TotalDeductions);
        Assert.Equal(48000m, payslip.NetPay);
    }

#endregion

#region 2. Mid-Month Joiner with Loss of Pay (Proration Check)

    [Fact]
    public void GenerateDraftPaySlip_MidMonthJoinerWithLop_ProratesEarningsAndStatutory()
    {
        // Arrange
        var ctx = CreateBaseContext(600000m); // ₹50,000 monthly CTC
        ctx.ActualDaysInMonth = 30;
        ctx.TotalLopDays = 15;
        ctx.PaidDays = 15; // 50% Proration

        // Act
        var payslip = _sut.GenerateDraftPaySlip(ctx);

        // Assert
        // Gross should be 50,000 * 0.5 = 25,000
        Assert.Equal(25000m, payslip.GrossPay);

        // EPF Capped Ceiling Prorated = 15,000 * 0.5 = 7,500. 12% of 7,500 = 900
        var epfItem = payslip.LineItems.FirstOrDefault(l => l.ComponentName == "EPF Employee Contribution");
        Assert.NotNull(epfItem);
        Assert.Equal(900m, epfItem.Amount);
    }

#endregion

#region 3. Ad-Hoc Adjustments & Approved Reimbursements

    [Fact]
    public void GenerateDraftPaySlip_AdHocAdjustmentsAndReimbursements_UpdatesGrossAndNetPay()
    {
        // Arrange
        var ctx = CreateBaseContext(600000m);

        var bonusComponent = new EarningComponent
        {
            Id = Guid.NewGuid(), DisplayName = "Performance Bonus", OrganizationId = ctx.Employee.OrganizationId
        };

        var damageDeductionComponent = new DeductionComponent
        {
            Id = Guid.NewGuid(), DeductionName = "Damage Recovery", OrganizationId = ctx.Employee.OrganizationId
        };

        ctx.Adjustments =
        [
            new()
            {
                AdjustmentType = PayslipLineItemType.Earning,
                EarningComponentId = bonusComponent.Id,
                EarningComponent = bonusComponent,
                Amount = 5000m
            },
            new()
            {
                AdjustmentType = PayslipLineItemType.Deduction,
                DeductionComponentId = damageDeductionComponent.Id,
                DeductionComponent = damageDeductionComponent,
                Amount = 1000m
            }
        ];

        var reimbComponent = new ReimbursementComponent
        {
            Id = Guid.NewGuid(), DisplayName = "Fuel Reimbursement", OrganizationId = ctx.Employee.OrganizationId
        };

        ctx.ApprovedClaims =
        [
            new()
            {
                ReimbursementComponentId = reimbComponent.Id,
                ReimbursementComponent = reimbComponent,
                ApprovedAmount = 2000m
            }
        ];

        // Act
        var payslip = _sut.GenerateDraftPaySlip(ctx);

        // Assert
        // Gross = 50,000 CTC + 5,000 Bonus = 55,000
        Assert.Equal(55000m, payslip.GrossPay);

        // Deductions = 1,800 EPF + 200 PT + 1,000 Damage Recovery = 3,000
        Assert.Equal(3000m, payslip.TotalDeductions);

        // Net Pay = 55,000 Gross + 2,000 Reimbursement - 3,000 Deductions = 54,000
        Assert.Equal(54000m, payslip.NetPay);
    }

#endregion

#region 4. Full and Final Settlement (FnF) Run

    [Fact]
    public void GenerateDraftPaySlip_FullAndFinalSettlement_IncludesGratuityLeaveEncashmentAndNoticeRecovery()
    {
        // Arrange
        var ctx = CreateBaseContext(720000m); // ₹60,000 monthly CTC (Basic = ₹30,000)
        ctx.RunType = PayrollRunType.FullAndFinalSettlement;

        // Employee joined 6 years ago
        ctx.Employee.JoinedAt = new(2017, 10, 1);
        ctx.Employee.ExitDate = new DateOnly(2023, 10, 31);

        ctx.FnfActiveLeaveBalance = 10m;
        ctx.FnfRequiredNoticeDays = 30;
        ctx.FnfNoticeDaysServed = 10; // Shortfall = 20 days

        // Act
        var payslip = _sut.GenerateDraftPaySlip(ctx);

        // Assert
        // Gratuity: (15/26) * 30,000 * 6 = 103,846.15
        var gratuityItem = payslip.LineItems.FirstOrDefault(l => l.ComponentName == "Gratuity");
        Assert.NotNull(gratuityItem);
        Assert.Equal(103846.15m, gratuityItem.Amount);

        // Leave Encashment: (30,000 / 30) * 10 = 10,000
        var encashmentItem = payslip.LineItems.FirstOrDefault(l => l.ComponentName == "Leave Encashment");
        Assert.NotNull(encashmentItem);
        Assert.Equal(10000m, encashmentItem.Amount);

        // Notice Recovery Deduction: (60,000 / 30) * 20 = 40,000
        var noticeRecoveryItem = payslip.LineItems.FirstOrDefault(l => l.ComponentName == "Notice Pay Recovery");
        Assert.NotNull(noticeRecoveryItem);
        Assert.Equal(40000m, noticeRecoveryItem.Amount);
    }

#endregion

#region 5. Year-To-Date (YTD) Accumulation

    [Fact]
    public void GenerateDraftPaySlip_LastFinalizedPayslip_AccumulatesYtdAmounts()
    {
        // Arrange
        var ctx = CreateBaseContext(600000m);

        ctx.LastFinalizedPayslip = new()
        {
            LineItems =
            [
                new()
                {
                    ComponentName = "Basic",
                    ComponentType = PayslipLineItemType.Earning,
                    YtdAmount = 50000m
                },
                new()
                {
                    ComponentName = "EPF Employee Contribution",
                    ComponentType = PayslipLineItemType.Statutory,
                    YtdAmount = 3600m
                }
            ]
        };

        // Act
        var payslip = _sut.GenerateDraftPaySlip(ctx);

        // Assert
        // Basic YTD = 50,000 (Last) + 25,000 (Current) = 75,000
        var basicItem = payslip.LineItems.First(l => l.ComponentName == "Basic");
        Assert.Equal(75000m, basicItem.YtdAmount);

        // EPF YTD = 3,600 (Last) + 1,800 (Current) = 5,400
        var epfItem = payslip.LineItems.First(l => l.ComponentName == "EPF Employee Contribution");
        Assert.Equal(5400m, epfItem.YtdAmount);
    }

#endregion
}