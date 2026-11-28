using Seyal.Data;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Domain.Enums;
using Seyal.Domain.Services.Payroll;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class OfferSalaryService(AppDbContext db,
                                       IPayrollDependencyGraphBuilder graph,
                                       IExpressionEvaluatorService evaluator)
{
    public async Task<OfferSalarySnapshot> CalculateAsync(CandidateOnboarding c, CancellationToken ct)
    {
        if (c.OfferedAnnualCtc <= 0 ||
            c.OfferedAnnualCtc > 1000000000m ||
            c.SalaryComponents.Count > 100 ||
            c.SalaryComponents.Select(x => (x.ComponentId, x.ComponentType)).Distinct().Count() !=
            c.SalaryComponents.Count)
        {
            throw new ApiException(
                400,
                "A positive annual CTC and unique optional salary components are required.");
        }

        var manualLines = ManualLines(c);

        if (c.SalaryComponents.Count == 0)
        {
            var manualSnapshot = new OfferSalarySnapshot { AnnualCtc = c.OfferedAnnualCtc, Lines = manualLines };
            CompleteSnapshot(manualSnapshot, null);

            return manualSnapshot;
        }

        var ids = c.SalaryComponents.Select(x => x.ComponentId).ToArray();
        var earnings = await db.EarningComponents.AsNoTracking()
                               .Where(x => ids.Contains(x.Id) && x.Status == ComponentStatus.Active)
                               .ToDictionaryAsync(x => x.Id, ct);
        var deductions = await db.DeductionComponents.AsNoTracking()
                                 .Where(x => ids.Contains(x.Id) && x.Status == ComponentStatus.Active)
                                 .ToDictionaryAsync(x => x.Id, ct);

        foreach (var input in c.SalaryComponents)
        {
            if (input.Value < 0 ||
                input.Value > 1000000000m ||
                !Enum.IsDefined(input.CalculationType) ||
                (input.ComponentType == PayslipLineItemType.Earning && !earnings.ContainsKey(input.ComponentId)) ||
                (input.ComponentType == PayslipLineItemType.Deduction &&
                 (!deductions.ContainsKey(input.ComponentId) ||
                  input.CalculationType != ComponentValueType.FlatAmount)) ||
                input.ComponentType is not (PayslipLineItemType.Earning or PayslipLineItemType.Deduction))
            {
                throw new ApiException(
                    400,
                    "Invalid salary component or calculation type; deductions require flat monthly amounts.");
            }
        }
        var selected = c.SalaryComponents.Where(x => x.ComponentType == PayslipLineItemType.Earning)
                        .ToDictionary(x => x.ComponentId);

        // Stable node names support several custom allowances of the same earning type.
        var aliases = new Dictionary<string, List<Guid>>(StringComparer.OrdinalIgnoreCase);

        foreach (var id in selected.Keys)
        {
            var type = earnings[id].EarningType.ToString().ToLowerInvariant();

            foreach (var alias in new[]
                     {
                         type, "earning_" + type + "_amount", "earning_" + type + "_" + id.ToString("N") + "_amount"
                     })
            {
                if (!aliases.TryGetValue(alias, out var idsForAlias))
                    aliases[alias] = idsForAlias = [];
                idsForAlias.Add(id);
            }
        }
        var nodes = selected.Values.Select(x =>
        {
            var dependencies = x.CalculationType == ComponentValueType.FlatAmount
                                   ? []
                                   : earnings[x.ComponentId].FormulaBasedOn.Select(dependency =>
                                   {
                                       if (!aliases.TryGetValue(dependency, out var targets))
                                           return dependency;

                                       if (targets.Count != 1)
                                       {
                                           throw new InvalidOperationException(
                                               "Ambiguous salary component dependency.");
                                       }

                                       return targets[0].ToString("N");
                                   }).ToArray();

            return new ComponentNode(x.ComponentId, x.ComponentId.ToString("N"), x.ComponentType, dependencies);
        });
        var vars = new Dictionary<string, decimal>
        {
            ["fixed_monthly_remuneration"] = c.OfferedAnnualCtc / 12m,
            ["actual_days_in_a_month"] = DateTime.DaysInMonth(c.ProposedJoiningDate.Year, c.ProposedJoiningDate.Month),
            ["paid_days_in_a_month"] = DateTime.DaysInMonth(c.ProposedJoiningDate.Year, c.ProposedJoiningDate.Month),
            ["lop_days_in_a_month"] = 0
        };
        var result = new OfferSalarySnapshot { AnnualCtc = c.OfferedAnnualCtc };

        try
        {
            foreach (var id in graph.BuildExecutionOrder(nodes))
            {
                var input = selected[id];
                var config = earnings[id];
                var amount = input.CalculationType == ComponentValueType.FlatAmount
                                 ? input.Value
                                 : config.IsFormulaBasedCalculationSupported &&
                                   !string.IsNullOrWhiteSpace(config.CalculationFormula)
                                     ? evaluator.Evaluate(config.CalculationFormula, vars)
                                     : c.OfferedAnnualCtc / 12m * input.Value / 100m;
                amount = Math.Round(amount, 2);

                if (amount < 0 || amount > 1000000000m)
                    throw new InvalidOperationException();

                result.Lines.Add(
                    new(id, config.DisplayName, "Earning", input.CalculationType, input.Value, amount, amount * 12));
                var key = "earning_" + config.EarningType.ToString().ToLowerInvariant();
                vars[key + "_amount"] = amount;
                vars[key + "_" + id.ToString("N") + "_amount"] = amount;
            }
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            throw new ApiException(
                400,
                "Salary formulas could not be evaluated. Check dependencies and provide required component values.");
        }

        foreach (var input in c.SalaryComponents.Where(x => x.ComponentType == PayslipLineItemType.Deduction))
        {
            result.Lines.Add(
                new(
                    input.ComponentId,
                    deductions[input.ComponentId].DeductionName,
                    "Deduction",
                    input.CalculationType,
                    input.Value,
                    input.Value,
                    input.Value * 12));
        }

        result.Lines.AddRange(manualLines);
        CompleteSnapshot(result, earnings.Where(x => x.Value.IsIncludedInCtc).Select(x => x.Key).ToHashSet());

        return result;
    }

    private static List<OfferSalaryLine> ManualLines(CandidateOnboarding c)
    {
        if (c.AdditionalSalaryLines.Count > 30 ||
            c.AdditionalSalaryLines.Any(x => x.ComponentId != null ||
                                             string.IsNullOrWhiteSpace(x.Name) ||
                                             x.Name.Length > 200 ||
                                             x.Category is not ("Earning" or "Deduction" or "EmployerContribution") ||
                                             x.Monthly < 0 ||
                                             x.Monthly > 1000000000m))
        {
            throw new ApiException(
                400,
                "Manual lines must be named monthly earnings, deductions or employer contributions.");
        }

        return c.AdditionalSalaryLines.Select(x => x with
        {
            Name = x.Name.Trim(), Monthly = Math.Round(x.Monthly, 2), Annual = Math.Round(x.Monthly, 2) * 12,
            CalculationType = ComponentValueType.FlatAmount, Value = Math.Round(x.Monthly, 2)
        }).ToList();
    }

    private static void CompleteSnapshot(OfferSalarySnapshot result, HashSet<Guid>? includedEarnings)
    {
        var hasEarnings = result.Lines.Any(x => x.Category == "Earning");
        result.MonthlyGross = hasEarnings ? result.Lines.Where(x => x.Category == "Earning").Sum(x => x.Monthly) : null;
        var ctcEarnings = result.Lines
                                .Where(x => x.Category == "Earning" &&
                                            (!x.ComponentId.HasValue ||
                                             includedEarnings!.Contains(x.ComponentId.Value)))
                                .Sum(x => x.Annual);
        var contributions = result.Lines.Where(x => x.Category == "EmployerContribution").Sum(x => x.Annual);

        if (contributions > result.AnnualCtc ||
            (hasEarnings && Math.Abs(ctcEarnings + contributions - result.AnnualCtc) > 0.12m))
        {
            throw new ApiException(
                400,
                "Annual CTC must equal included earnings plus employer contributions (within rounding).");
        }
    }
}