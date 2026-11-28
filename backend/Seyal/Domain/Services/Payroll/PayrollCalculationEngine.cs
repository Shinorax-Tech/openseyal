using System.Globalization;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Investments;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Entities.Statutory;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Services.Payroll;

public class PayrollCalculationContext
{
    public PayrollRunType RunType { get; set; }
    public DateOnly PayPeriodStart { get; set; }
    public DateOnly PayPeriodEnd { get; set; }

    public Employee Employee { get; set; } = null!;
    public PaySchedule PaySchedule { get; set; } = null!;

    // The structured salary payload
    public Salary ActiveSalary { get; set; } = null!;
    internal IEnumerable<SalaryRevisionArrears> SalaryRevisionArrears { get; set; } = [];

    // Configurations
    public List<EarningComponent> ActiveEarningConfigs { get; set; } = [];
    public List<DeductionComponent> ActiveDeductionConfigs { get; set; } = [];
    public EpfConfiguration? EpfConfig { get; set; }
    public EsiConfiguration? EsiConfig { get; set; }
    public ProfessionalTaxConfiguration? PtConfig { get; set; }
    public LabourWelfareFundConfiguration? LwfConfig { get; set; }

    // Historical & Transactional Data
    public PaySlip? LastFinalizedPayslip { get; set; }
    public InvestmentDeclaration? ActiveTaxDeclaration { get; set; }
    public List<ReimbursementClaim> ApprovedClaims { get; set; } = [];

    // Time & Attendance
    public int ActualDaysInMonth { get; set; }
    public decimal TotalLopDays { get; set; }
    public decimal PaidDays { get; set; }
    public List<OvertimeCalculationContext> OvertimeDays { get; set; } = [];

    // Ad-Hoc
    public List<PayrollAdjustment> Adjustments { get; set; } = [];

    // Full and Final Settlement Details
    public decimal? FnfActiveLeaveBalance { get; set; }
    public IReadOnlyList<StatutoryLeaveCashout> StatutoryLeaveCashouts { get; set; } = [];
    public LeaveEncashmentResult? FnfEncashmentSnapshot { get; set; }
    public LeaveEncashmentResult? CalculatedEncashment { get; internal set; }
    public decimal EncashmentMonthlyBasic { get; internal set; }
    public int? FnfRequiredNoticeDays { get; set; }
    public int? FnfNoticeDaysServed { get; set; }

    // Deferral Arrears
    public int DeferredArrearsDays { get; set; }
}

public interface IPayrollCalculationEngine
{
    PaySlip GenerateDraftPaySlip(PayrollCalculationContext ctx);
}

public class PayrollCalculationEngine(IPayrollDependencyGraphBuilder graphBuilder,
                                      IExpressionEvaluatorService expressionEvaluator,
                                      IStatutoryCalculationService statutoryService,
                                      ITdsProjectionService tdsService,
                                      IArrearsCalculationService arrearsService,
                                      IFullAndFinalSettlementService fnfService,
                                      IOvertimeCalculationService overtimeService) : IPayrollCalculationEngine
{
    public PaySlip GenerateDraftPaySlip(PayrollCalculationContext ctx)
    {
        var lineItems = new List<PaySlipLineItem>();
        var ncalcVariables = new Dictionary<string, decimal>
        {
            ["actual_days_in_a_month"] = ctx.ActualDaysInMonth,
            ["lop_days_in_a_month"] = ctx.TotalLopDays,
            ["paid_days_in_a_month"] = ctx.PaidDays,
            ["fixed_monthly_remuneration"] = ctx.ActiveSalary.AnnualCtc / 12m
        };

        var prorationFactor = ctx.ActualDaysInMonth > 0 ? ctx.PaidDays / ctx.ActualDaysInMonth : 1m;

        var earnings = ctx.ActiveSalary.Earnings.ToList();
        var graphNodes = earnings.Select(e => new ComponentNode(
            e.EarningComponentId,
            e.EarningComponent.EarningType.ToString().ToLower(CultureInfo.InvariantCulture),
            PayslipLineItemType.Earning,
            e.EarningComponent.FormulaBasedOn)).ToList();

        var executionOrder = graphBuilder.BuildExecutionOrder(graphNodes);

        var componentArrears = new Dictionary<Guid, decimal>();

        if (ctx.DeferredArrearsDays > 0)
        {
            var prevMonthDays = DateTime.DaysInMonth(
                ctx.PayPeriodStart.AddMonths(-1).Year,
                ctx.PayPeriodStart.AddMonths(-1).Month);
            var arrearsProrationFactor = (decimal)ctx.DeferredArrearsDays / prevMonthDays;

            var ncalcVariablesArrears = new Dictionary<string, decimal>
            {
                ["actual_days_in_a_month"] = prevMonthDays,
                ["lop_days_in_a_month"] = 0m,
                ["paid_days_in_a_month"] = ctx.DeferredArrearsDays,
                ["fixed_monthly_remuneration"] = ctx.ActiveSalary.AnnualCtc / 12m
            };

            foreach (var compId in executionOrder)
            {
                var empEarning = earnings.First(e => e.EarningComponentId == compId);
                var config = empEarning.EarningComponent;
                var standardAmount = 0m;

                if (empEarning.CalculationType == ComponentValueType.FlatAmount)
                    standardAmount = empEarning.Value;
                else if (config.IsFormulaBasedCalculationSupported &&
                         !string.IsNullOrWhiteSpace(config.CalculationFormula))
                    standardAmount = expressionEvaluator.Evaluate(config.CalculationFormula, ncalcVariablesArrears);
                else if (empEarning.CalculationType == ComponentValueType.Percentage)
                    standardAmount = ctx.ActiveSalary.AnnualCtc / 12m * (empEarning.Value / 100m);

                if (config.IsProRata)
                    standardAmount *= arrearsProrationFactor;
                standardAmount = Math.Round(standardAmount, 2);

                var safeId = config.Id.ToString("N");
                var typeKey = $"earning_{config.EarningType.ToString().ToLower(CultureInfo.InvariantCulture)}";

                ncalcVariablesArrears[$"{typeKey}_{safeId}_amount"] = standardAmount;
                ncalcVariablesArrears[$"{typeKey}_amount"] = standardAmount;
                componentArrears[config.Id] = standardAmount;
            }
        }

        var totalGross = 0m;
        var oneTimeGross = 0m;
        var baseEpfWage = 0m;
        var currentMonthNps = 0m;

        // Track unprorated expectations for precise FNF boundaries & TDS Projections
        var standardBasic = 0m;
        var standardHra = 0m;
        var standardRecurringGross = 0m;
        var standardNps = 0m;

        foreach (var compId in executionOrder)
        {
            var empEarning = earnings.First(e => e.EarningComponentId == compId);
            var config = empEarning.EarningComponent;
            var evaluatedAmount = 0m;

            if (empEarning.CalculationType == ComponentValueType.FlatAmount)
                evaluatedAmount = empEarning.Value;
            else if (config.IsFormulaBasedCalculationSupported && !string.IsNullOrWhiteSpace(config.CalculationFormula))
                evaluatedAmount = expressionEvaluator.Evaluate(config.CalculationFormula, ncalcVariables);
            else if (empEarning.CalculationType == ComponentValueType.Percentage)
                evaluatedAmount = ctx.ActiveSalary.AnnualCtc / 12m * (empEarning.Value / 100m);

            // Capture Unprorated standards
            if (config.EarningType == EarningType.Basic)
                standardBasic = evaluatedAmount;
            if (config.EarningType == EarningType.Hra)
                standardHra = evaluatedAmount;
            if (!config.IsVariable)
                standardRecurringGross += evaluatedAmount;
            if (config.DisplayName.Contains("NPS", StringComparison.OrdinalIgnoreCase))
                standardNps = evaluatedAmount;

            if (config.IsProRata)
                evaluatedAmount *= prorationFactor;
            evaluatedAmount = Math.Round(evaluatedAmount, 2);

            var safeId = config.Id.ToString("N");
            var typeKey = $"earning_{config.EarningType.ToString().ToLower(CultureInfo.InvariantCulture)}";

            ncalcVariables[$"{typeKey}_{safeId}_amount"] = evaluatedAmount;
            ncalcVariables[$"{typeKey}_amount"] = evaluatedAmount;

            totalGross += evaluatedAmount;
            if (config.IsIncludedInEpf)
                baseEpfWage += evaluatedAmount;

            if (config.IsVariable)
                oneTimeGross += evaluatedAmount;

            if (config.DisplayName.Contains("NPS", StringComparison.OrdinalIgnoreCase))
                currentMonthNps += evaluatedAmount;

            lineItems.Add(
                new()
                {
                    ReferenceComponentId = config.Id,
                    ComponentName = config.DisplayName,
                    ComponentType = PayslipLineItemType.Earning,
                    Amount = evaluatedAmount
                });

            if (componentArrears.TryGetValue(config.Id, out var arrAmount) && arrAmount > 0)
            {
                totalGross += arrAmount;
                oneTimeGross += arrAmount;
                if (config.IsIncludedInEpf)
                    baseEpfWage += arrAmount;

                lineItems.Add(
                    new()
                    {
                        ReferenceComponentId = config.Id,
                        ComponentName = $"Arrears - {config.DisplayName}",
                        ComponentType = PayslipLineItemType.Earning,
                        IsArrears = true,
                        Amount = arrAmount
                    });
            }
        }

        // Recompute draft overtime from observed attendance. Never persist generated adjustments:
        // regeneration must replace earnings without creating duplicate payouts or leave credits.
        var overtimeHours = new Dictionary<(Guid PolicyId, int Year, int Month), decimal>();

        foreach (var day in ctx.OvertimeDays.Where(_ => ctx.RunType != PayrollRunType.OffCycle)
                               .OrderBy(d => d.TimeSheets.Single().Date))
        {
            var sheet = day.TimeSheets.Single();

            if (sheet.Date < ctx.Employee.JoinedAt ||
                sheet.Date > ctx.Employee.ExitDate.GetValueOrDefault(DateOnly.MaxValue))
                continue;

            if (ctx.ActualDaysInMonth <= 0 || day.AttendancePolicy.FullDayHours <= 0)
                throw new InvalidOperationException("Overtime requires positive payroll divisor and full-day hours.");

            var key = (day.OvertimePolicy.Id, sheet.Date.Year, sheet.Date.Month);
            var input = new OvertimeCalculationContext
            {
                OrganizationId = ctx.Employee.OrganizationId, EmployeeId = ctx.Employee.Id,
                PeriodStart = ctx.PayPeriodStart, PeriodEnd = ctx.PayPeriodEnd,
                OvertimePolicy = day.OvertimePolicy, AttendancePolicy = day.AttendancePolicy,
                WorkWeekProfile = day.WorkWeekProfile, PublicHolidays = day.PublicHolidays, TimeSheets = day.TimeSheets,
                HourlyRate = standardBasic / ctx.ActualDaysInMonth / day.AttendancePolicy.FullDayHours,
                AvailableOvertimeHours = Math.Max(
                    0,
                    day.OvertimePolicy.MaxOvertimeHoursPerMonth - overtimeHours.GetValueOrDefault(key)),
                OvertimeEarningComponentId = ctx.ActiveEarningConfigs
                                                .SingleOrDefault(c => c.EarningType == EarningType.Overtime)?.Id
            };
            var overtime = overtimeService.CalculateOvertime(input);
            overtimeHours[key] = overtimeHours.GetValueOrDefault(key) + overtime.TotalApprovedOvertimeHours;

            if (sheet.Date < ctx.PayPeriodStart || sheet.Date > ctx.PayPeriodEnd)
                continue;
            if (overtime.MonetaryAdjustment is not { } adjustment)
                continue;

            var component = ctx.ActiveEarningConfigs.Single(c => c.Id == adjustment.EarningComponentId);
            lineItems.Add(
                new()
                {
                    AttributionBranchId = sheet.BranchId, AttributionDate = sheet.Date,
                    ReferenceComponentId = component.Id, ComponentName = component.DisplayName,
                    ComponentType = PayslipLineItemType.Earning, Amount = adjustment.Amount
                });
            totalGross += adjustment.Amount;

            // Current-period overtime is already taxable through totalGross. It is not a
            // recurring salary expectation or an additional annual projection adjustment.
            if (component.IsIncludedInEpf)
                baseEpfWage += adjustment.Amount;
        }

        ncalcVariables["total_gross"] = totalGross;

        foreach (var empDeduction in ctx.ActiveSalary.Deductions)
        {
            var config = empDeduction.DeductionComponent;
            lineItems.Add(
                new()
                {
                    ReferenceComponentId = config.Id,
                    ComponentName = config.DeductionName,
                    ComponentType = PayslipLineItemType.Deduction,
                    Amount = empDeduction.Value
                });
        }

        foreach (var adj in ctx.Adjustments)
        {
            lineItems.Add(
                new()
                {
                    AttributionBranchId = adj.BranchId, AttributionDate = adj.AttributionDate,
                    ReferenceComponentId = adj.EarningComponentId ?? adj.DeductionComponentId,
                    ComponentName = adj.AdjustmentType == PayslipLineItemType.Earning
                                        ? adj.EarningComponent!.DisplayName
                                        : adj.DeductionComponent!.DeductionName,
                    ComponentType = adj.AdjustmentType,
                    Amount = adj.Amount
                });

            if (adj.AdjustmentType == PayslipLineItemType.Earning)
            {
                totalGross += adj.Amount;
                oneTimeGross += adj.Amount;
            }
        }

        if (ctx.EpfConfig != null)
        {
            var statutoryAge = ctx.Employee.DateOfBirth is { } dob
                                   ? CalculateAge(dob, ctx.PayPeriodEnd)
                                   : throw new InvalidOperationException(
                                         "Date of birth is required for age-dependent EPF/EPS calculations.");
            var epfResult = statutoryService.CalculateEpf(
                baseEpfWage,
                ctx.ActualDaysInMonth,
                ctx.PaidDays,
                statutoryAge,
                ctx.EpfConfig);

            if (epfResult.EmployeeContribution > 0)
            {
                lineItems.Add(
                    new()
                    {
                        ComponentName = "EPF Employee Contribution", ComponentType = PayslipLineItemType.Statutory,
                        Amount = epfResult.EmployeeContribution
                    });
            }
        }

        if (ctx.EsiConfig != null)
        {
            var esiContinued =
                ctx.LastFinalizedPayslip?.LineItems.Any(li => li.ComponentName == "ESI Employee Contribution") ?? false;
            var esiResult = statutoryService.CalculateEsi(totalGross, esiContinued, ctx.EsiConfig);

            if (esiResult.EmployeeContribution > 0)
            {
                lineItems.Add(
                    new()
                    {
                        ComponentName = "ESI Employee Contribution", ComponentType = PayslipLineItemType.Statutory,
                        Amount = esiResult.EmployeeContribution
                    });
            }
        }

        var currentMonthPtAmount = 0m;

        if (ctx.PtConfig != null)
        {
            var monthName = ctx.PayPeriodEnd.ToString("MMMM", CultureInfo.InvariantCulture);
            var isFemale = ctx.Employee.Gender?.Equals("Female", StringComparison.OrdinalIgnoreCase) ?? false;
            var ptResult = statutoryService.CalculateProfessionalTax(totalGross, monthName, isFemale, ctx.PtConfig);

            if (ptResult.DeductionAmount > 0)
            {
                currentMonthPtAmount = ptResult.DeductionAmount;
                lineItems.Add(
                    new()
                    {
                        ComponentName = "Professional Tax", ComponentType = PayslipLineItemType.Statutory,
                        Amount = currentMonthPtAmount
                    });
            }
        }

        if (ctx.LwfConfig != null)
        {
            // Evaluate LWF deduction against the actual configuration cycle to resolve.
            var isLwfMonth = ctx.LwfConfig.DeductionCycle switch
            {
                StatutoryDeductionCycle.Monthly => true,
                StatutoryDeductionCycle.HalfYearly => ctx.PayPeriodEnd.Month is 6 or 12,
                StatutoryDeductionCycle.Yearly => ctx.PayPeriodEnd.Month == 12,
                _ => false
            };

            var lwfResult = statutoryService.CalculateLwf(isLwfMonth, ctx.LwfConfig);

            if (lwfResult.EmployeeContribution > 0)
            {
                lineItems.Add(
                    new()
                    {
                        ComponentName = "Labour Welfare Fund", ComponentType = PayslipLineItemType.Statutory,
                        Amount = lwfResult.EmployeeContribution
                    });
            }
        }

        var totalArrearsEarnings = 0m;

        foreach (var revisionArrears in ctx.SalaryRevisionArrears)
        {
            var arrears = arrearsService.CalculateArrears(
                revisionArrears.Revision,
                revisionArrears.HistoricalPayslips,
                ctx.ActiveEarningConfigs,
                ctx.ActiveDeductionConfigs);

            foreach (var arr in arrears)
            {
                lineItems.Add(
                    new()
                    {
                        ReferenceComponentId = arr.ComponentId, ComponentName = $"Arrears - {arr.ComponentName}",
                        ComponentType = arr.ComponentType, IsArrears = true, Amount = arr.ArrearsAmount,
                        SalaryRevisionId = revisionArrears.Revision.Id
                    });

                if (arr.ComponentType == PayslipLineItemType.Earning)
                    totalArrearsEarnings += arr.ArrearsAmount;
            }
        }

        totalGross += totalArrearsEarnings;
        oneTimeGross += totalArrearsEarnings;

        var taxableOneTimeGross = oneTimeGross;

        foreach (var cashout in ctx.StatutoryLeaveCashouts.Where(c => c.PayoutAmount > 0m))
        {
            lineItems.Add(
                new()
                {
                    ComponentName = "Statutory Leave Encashment", ComponentType = PayslipLineItemType.Earning,
                    AttributionBranchId = cashout.BranchId, AttributionDate = cashout.AsOf,
                    Amount = cashout.PayoutAmount
                });
            totalGross += cashout.PayoutAmount;
            taxableOneTimeGross += cashout.TaxableAmount;
        }

        if (ctx is { RunType: PayrollRunType.FullAndFinalSettlement, Employee.ExitDate: not null })
        {
            // Gratuity MUST use the standard unprorated monthly basic (Last Drawn standard salary), never prorated.
            var gratuity =
                fnfService.CalculateGratuity(ctx.Employee.JoinedAt, ctx.Employee.ExitDate.Value, standardBasic);

            if (gratuity.IsEligible)
            {
                lineItems.Add(
                    new()
                    {
                        ComponentName = "Gratuity", ComponentType = PayslipLineItemType.Earning,
                        Amount = gratuity.PayoutAmount
                    });
                totalGross += gratuity.PayoutAmount;
                taxableOneTimeGross += gratuity.TaxableAmount;
            }

            if (ctx.FnfEncashmentSnapshot != null || ctx.FnfActiveLeaveBalance is > 0)
            {
                var encashment = ctx.FnfEncashmentSnapshot ??
                                 fnfService.CalculateLeaveEncashment(standardBasic, ctx.FnfActiveLeaveBalance!.Value);
                ctx.CalculatedEncashment = encashment;
                ctx.EncashmentMonthlyBasic = standardBasic;

                if (encashment.PayoutAmount > 0)
                {
                    lineItems.Add(
                        new()
                        {
                            ComponentName = "Leave Encashment", ComponentType = PayslipLineItemType.Earning,
                            Amount = encashment.PayoutAmount
                        });
                    totalGross += encashment.PayoutAmount;
                    taxableOneTimeGross += encashment.TaxableAmount;
                }
            }

            if (ctx is { FnfRequiredNoticeDays: not null, FnfNoticeDaysServed: not null })
            {
                var standardMonthlyGross = ctx.ActiveSalary.AnnualCtc / 12m;
                var noticeRecovery = fnfService.CalculateNoticePayRecovery(
                    standardMonthlyGross,
                    ctx.FnfRequiredNoticeDays.Value,
                    ctx.FnfNoticeDaysServed.Value);

                if (noticeRecovery > 0)
                {
                    lineItems.Add(
                        new()
                        {
                            ComponentName = "Notice Pay Recovery", ComponentType = PayslipLineItemType.Deduction,
                            Amount = noticeRecovery
                        });
                }
            }
        }

        var taxDeclaration = ctx.ActiveTaxDeclaration ??
                             new InvestmentDeclaration
                             {
                                 TaxRegime = TaxRegime.India_New_2026,
                                 Items = []
                             };

        var currentMonthNumber = ctx.PayPeriodEnd.Month;
        const int fiscalStartMonth = 4;
        var elapsedMonths = (currentMonthNumber - fiscalStartMonth + 12) % 12 + 1;
        var remainingPeriods = 12 - elapsedMonths + 1;
        var futurePeriods = Math.Max(0, remainingPeriods - 1);

        var ytdGross = ctx.LastFinalizedPayslip?.LineItems
                          .Where(l => l.ComponentType == PayslipLineItemType.Earning)
                          .Sum(l => l.YtdAmount) ??
                       0m;

        // Future projections must utilize "Standard" unprorated expectations to avoid catastrophic under-deductions 
        // across the financial year if the employee is currently facing Loss of Pay (LOP). 
        var projectedAnnualGross = ytdGross + totalGross + standardRecurringGross * futurePeriods + taxableOneTimeGross;

        var ytdBasic = ctx.LastFinalizedPayslip?.LineItems
                          .Where(l => l.ComponentName.Equals("Basic", StringComparison.OrdinalIgnoreCase))
                          .Sum(l => l.YtdAmount) ??
                       0m;
        var currentMonthBasic = ncalcVariables.GetValueOrDefault("earning_basic_amount", 0m);
        var projectedAnnualBasic = ytdBasic + currentMonthBasic + standardBasic * futurePeriods;

        var ytdHra = ctx.LastFinalizedPayslip?.LineItems
                        .Where(l => l.ComponentName.Equals("HRA", StringComparison.OrdinalIgnoreCase))
                        .Sum(l => l.YtdAmount) ??
                     0m;
        var currentMonthHra = ncalcVariables.GetValueOrDefault("earning_hra_amount", 0m);
        var projectedAnnualHra = ytdHra + currentMonthHra + standardHra * futurePeriods;

        var ytdTax = ctx.LastFinalizedPayslip?.LineItems.Where(l => l.ComponentType == PayslipLineItemType.Tax)
                        .Sum(l => l.YtdAmount) ??
                     0m;

        var ytdPt = ctx.LastFinalizedPayslip?.LineItems.Where(l => l.ComponentName == "Professional Tax")
                       .Sum(l => l.YtdAmount) ??
                    0m;
        var projectedPt = ytdPt + currentMonthPtAmount + currentMonthPtAmount * futurePeriods;

        var ytdNps = ctx.LastFinalizedPayslip?.LineItems
                        .Where(l => l.ComponentName.Contains("NPS", StringComparison.OrdinalIgnoreCase))
                        .Sum(l => l.YtdAmount) ??
                     0m;
        var projectedNps = ytdNps + currentMonthNps + standardNps * futurePeriods;

        var fyEndYear = ctx.PayPeriodEnd.Month >= 4 ? ctx.PayPeriodEnd.Year + 1 : ctx.PayPeriodEnd.Year;
        var fyEndDate = new DateOnly(fyEndYear, 3, 31);
        var taxAge = 0;

        if (taxDeclaration.TaxRegime == TaxRegime.India_Old_2026)
        {
            taxAge = ctx.Employee.DateOfBirth is { } dob
                         ? CalculateAge(dob, fyEndDate)
                         : throw new InvalidOperationException(
                               "Date of birth is required for age-dependent tax calculations under the old regime.");
        }

        var taxCtx = new TdsCalculationContext(
            taxDeclaration.TaxRegime,
            taxAge,
            projectedAnnualGross,
            projectedAnnualBasic,
            projectedAnnualHra,
            projectedPt,
            ytdTax,
            remainingPeriods,
            taxDeclaration.Items.ToList(),
            projectedNps);

        var tdsAmount = tdsService.CalculateMonthlyTds(taxCtx);

        if (tdsAmount > 0)
        {
            lineItems.Add(
                new()
                {
                    ComponentName = "Income Tax (TDS)",
                    ComponentType = PayslipLineItemType.Tax,
                    Amount = tdsAmount
                });
        }

        var totalReimbursements = 0m;

        foreach (var claim in ctx.ApprovedClaims)
        {
            lineItems.Add(
                new()
                {
                    AttributionBranchId = claim.BranchId, AttributionDate = claim.ClaimDate,
                    ReferenceComponentId = claim.ReimbursementComponentId,
                    ComponentName = claim.ReimbursementComponent.DisplayName,
                    ComponentType = PayslipLineItemType.Reimbursement, Amount = claim.ApprovedAmount, IsArrears = false
                });
            totalReimbursements += claim.ApprovedAmount;
        }

        var totalDeductions = lineItems.Where(li =>
            li.ComponentType is PayslipLineItemType.Deduction or
                                PayslipLineItemType.Tax or
                                PayslipLineItemType.Statutory).Sum(li => li.Amount);
        var netPay = totalGross + totalReimbursements - totalDeductions;

        var payslip = new PaySlip
        {
            OrganizationId = ctx.Employee.OrganizationId,
            EmployeeId = ctx.Employee.Id,
            SalaryId = ctx.ActiveSalary.Id,
            BankDetailId = ctx.Employee.BankDetails.FirstOrDefault(b => b.EffectiveTo == null)?.Id,
            PayPeriodStart = ctx.PayPeriodStart,
            PayPeriodEnd = ctx.PayPeriodEnd,
            Status = PayslipStatus.Draft,
            AppliedDivisor = ctx.ActualDaysInMonth,
            TotalLopDays = ctx.TotalLopDays,
            GrossPay = Math.Round(totalGross, 2),
            TotalDeductions = Math.Round(totalDeductions, 2),
            NetPay = Math.Round(netPay, 2),
            LineItems = lineItems
        };

        if (ctx.LastFinalizedPayslip != null)
        {
            var previousYtd = ctx.LastFinalizedPayslip.LineItems.GroupBy(li => li.ComponentName)
                                 .ToDictionary(g => g.Key, g => g.Sum(li => li.YtdAmount));

            foreach (var item in payslip.LineItems)
            {
                // Dated overtime can produce several lines for one component. Carry forward its
                // history once so summing line YTD amounts remains accurate next month.
                item.YtdAmount = previousYtd.GetValueOrDefault(item.ComponentName) + item.Amount;
                previousYtd.Remove(item.ComponentName);
            }
        }
        else
        {
            foreach (var item in payslip.LineItems)
                item.YtdAmount = item.Amount;
        }

        return payslip;
    }

    private static int CalculateAge(DateOnly dob, DateOnly currentDate)
    {
        var age = currentDate.Year - dob.Year;
        if (currentDate < dob.AddYears(age))
            age--;

        return age;
    }
}