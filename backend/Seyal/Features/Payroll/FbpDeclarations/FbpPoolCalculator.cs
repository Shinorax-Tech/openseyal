using NCalc.Exceptions;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services.Payroll;

namespace Seyal.Features.Payroll.FbpDeclarations;

public sealed class FbpPoolCalculator(AppDbContext db,
                                      IPayrollDependencyGraphBuilder graph,
                                      IExpressionEvaluatorService evaluator,
                                      ILogger<FbpPoolCalculator> logger)
{
    internal async Task<decimal> GetLimitAsync(Guid organizationId,
                                               Guid employeeId,
                                               FiscalPeriod period,
                                               CancellationToken ct)
        => Calculate(
            period,
            await LoadSalariesAsync(organizationId, [employeeId], period.StartDate, period.EndDate, ct));

    internal Task<List<Salary>> LoadSalariesAsync(Guid organizationId,
                                                  Guid[] employeeIds,
                                                  DateOnly start,
                                                  DateOnly end,
                                                  CancellationToken ct)
        => db.Salaries.AsNoTracking()
             .Where(s => s.OrganizationId == organizationId &&
                         employeeIds.Contains(s.EmployeeId) &&
                         s.EffectiveFrom <= end &&
                         (s.EffectiveTo == null || s.EffectiveTo >= start))
             .Include(s => s.Earnings).ThenInclude(e => e.EarningComponent)
             .OrderByDescending(s => s.EffectiveFrom).ThenBy(s => s.Id)
             .ToListAsync(ct);

    internal decimal Calculate(FiscalPeriod period, IEnumerable<Salary> salaries)
    {
        try
        {
            var budget = 0m;

            for (var offset = 0; offset < 12; offset++)
            {
                var date = period.StartDate.AddMonths(offset);
                var month = FiscalPeriod.FromMonth(date.Year, date.Month);
                var salary = salaries.FirstOrDefault(s => s.EffectiveFrom <= month.EndDate &&
                                                          (s.EffectiveTo == null || s.EffectiveTo >= month.StartDate));
                if (salary is not null)
                    budget += MonthlyBudget(salary, month.EndDate.Day);
            }

            return Math.Max(0m, budget);
        }
        catch (Exception ex) when (ex is NCalcException or
                                         ArithmeticException or
                                         ArgumentException or
                                         InvalidOperationException or
                                         FormatException or
                                         InvalidCastException)
        {
            logger.LogWarning(
                ex,
                "Could not calculate the salary-backed FBP pool for {FiscalYearStart}",
                period.StartDate);

            throw new ApiException(
                409,
                "The fiscal-year payroll FBP pool could not be calculated from the salary configuration.",
                "TotalFbpPool");
        }
    }

    private decimal MonthlyBudget(Salary salary, int daysInMonth)
    {
        var earnings = salary.Earnings.ToList();

        if (!earnings.Any(e => e.EarningComponent.IsFbpComponent))
            return 0m;

        var variables = new Dictionary<string, decimal>
        {
            ["fixed_monthly_remuneration"] = salary.AnnualCtc / 12m,
            ["actual_days_in_a_month"] = daysInMonth,
            ["paid_days_in_a_month"] = daysInMonth,
            ["lop_days_in_a_month"] = 0m
        };

        var hasFormulas = earnings.Any(e => e.CalculationType != ComponentValueType.FlatAmount &&
                                            e.EarningComponent.IsFormulaBasedCalculationSupported &&
                                            !string.IsNullOrWhiteSpace(e.EarningComponent.CalculationFormula));
        var byId = earnings.ToDictionary(e => e.EarningComponentId);
        var order = hasFormulas
                        ? graph.BuildExecutionOrder(
                            earnings.Select(e => new ComponentNode(
                                e.EarningComponentId,
                                e.EarningComponent.EarningType.ToString().ToLowerInvariant(),
                                PayslipLineItemType.Earning,
                                e.EarningComponent.FormulaBasedOn)))
                        : earnings.Select(e => e.EarningComponentId);

        var total = 0m;

        foreach (var id in order)
        {
            var earning = byId[id];
            var component = earning.EarningComponent;
            var amount = earning.CalculationType == ComponentValueType.FlatAmount
                             ? earning.Value
                             : component.IsFormulaBasedCalculationSupported &&
                               !string.IsNullOrWhiteSpace(component.CalculationFormula)
                                 ? evaluator.Evaluate(component.CalculationFormula, variables)
                                 : salary.AnnualCtc / 12m * (earning.Value / 100m);
            amount = Math.Round(amount, 2);

            var key = "earning_" + component.EarningType.ToString().ToLowerInvariant();
            variables[key + "_amount"] = amount;
            variables[key + "_" + id.ToString("N") + "_amount"] = amount;
            if (component.IsFbpComponent)
                total += amount;
        }

        return total;
    }
}