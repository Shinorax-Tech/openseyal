using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Services.Payroll;

public record ArrearsCalculationResultItem(Guid ComponentId,
                                           string ComponentName,
                                           PayslipLineItemType ComponentType,
                                           decimal ArrearsAmount);

public interface IArrearsCalculationService
{
    /// <summary>
    /// Calculates retroactive pay differences for historical payslips affected by a backdated salary revision.
    /// </summary>
    List<ArrearsCalculationResultItem> CalculateArrears(SalaryRevision approvedRevision,
                                                        List<PaySlip> historicalPayslips,
                                                        List<EarningComponent> activeEarningConfigs,
                                                        List<DeductionComponent> activeDeductionConfigs);
}

public class ArrearsCalculationService : IArrearsCalculationService
{
    public List<ArrearsCalculationResultItem> CalculateArrears(SalaryRevision approvedRevision,
                                                               List<PaySlip> historicalPayslips,
                                                               List<EarningComponent> activeEarningConfigs,
                                                               List<DeductionComponent> activeDeductionConfigs)
    {
        var arrearsItems = new List<ArrearsCalculationResultItem>();

        // Filter to only payslips that were paid/generated AFTER the effective date of the revision
        var affectedPayslips = historicalPayslips
                               .Where(p => p.Status is PayslipStatus.Paid or PayslipStatus.Generated &&
                                           p.PayPeriodEnd >= approvedRevision.EffectiveFrom)
                               .ToList();

        if (affectedPayslips.Count == 0)
            return arrearsItems;

        // Group the requested new components for quick lookup
        var newComponents = approvedRevision.Components.ToDictionary(c => c.ComponentId, c => c);

        foreach (var payslip in affectedPayslips)
        {
            // Calculate historical proration factor to apply to the NEW salary expectations
            // E.g., if they were on half-pay in August, their August arrears should also be halved.
            var prorationFactor = payslip.AppliedDivisor > 0
                                      ? (payslip.AppliedDivisor - payslip.TotalLopDays) / payslip.AppliedDivisor
                                      : 1m;

            // Calculate Expected vs Actual for EARNINGS
            foreach (var newComp in newComponents.Values.Where(c => c.ComponentType == PayslipLineItemType.Earning))
            {
                var earningConfig = activeEarningConfigs.FirstOrDefault(e => e.Id == newComp.ComponentId);

                if (earningConfig == null)
                    continue;

                // What they SHOULD have been paid
                var expectedAmount = newComp.Value;
                if (earningConfig.IsProRata)
                    expectedAmount *= prorationFactor;

                // What they ACTUALLY got paid
                var actualAmount = payslip.LineItems
                                          .Where(li => li.ReferenceComponentId == newComp.ComponentId && !li.IsArrears)
                                          .Sum(li => li.Amount);

                var difference = expectedAmount - actualAmount;

                if (difference != 0)
                {
                    arrearsItems.Add(
                        new(
                            newComp.ComponentId,
                            earningConfig.DisplayName,
                            PayslipLineItemType.Earning,
                            Math.Round(difference, 2)));
                }
            }

            // Calculate Expected vs Actual for DEDUCTIONS
            foreach (var newComp in newComponents.Values.Where(c => c.ComponentType == PayslipLineItemType.Deduction))
            {
                var deductionConfig = activeDeductionConfigs.FirstOrDefault(d => d.Id == newComp.ComponentId);

                if (deductionConfig == null)
                    continue;

                var expectedAmount = newComp.Value;

                // What they ACTUALLY got deducted
                var actualAmount = payslip.LineItems
                                          .Where(li => li.ReferenceComponentId == newComp.ComponentId && !li.IsArrears)
                                          .Sum(li => li.Amount);

                var difference = expectedAmount - actualAmount;

                if (difference != 0)
                {
                    arrearsItems.Add(
                        new(
                            newComp.ComponentId,
                            deductionConfig.DeductionName,
                            PayslipLineItemType.Deduction,
                            Math.Round(difference, 2)));
                }
            }

            // Reverse Components that were REMOVED from the new salary structure
            var removedHistoricalItems = payslip.LineItems
                                                .Where(li => li.ComponentType is PayslipLineItemType.Earning or
                                                                 PayslipLineItemType.Deduction)
                                                .Where(li =>
                                                    !li.IsArrears &&
                                                    li.ReferenceComponentId.HasValue &&
                                                    !newComponents.ContainsKey(li.ReferenceComponentId.Value));

            foreach (var removedItem in removedHistoricalItems)
            {
                // Expected is 0. Difference is (0 - Actual). 
                // E.g., if they were paid 5000 for an allowance that is now gone, difference is -5000 (negative arrear).
                var difference = 0m - removedItem.Amount;

                if (difference != 0)
                {
                    arrearsItems.Add(
                        new(
                            removedItem.ReferenceComponentId!.Value,
                            removedItem.ComponentName,
                            removedItem.ComponentType,
                            Math.Round(difference, 2)));
                }
            }
        }

        // Aggregate across all affected months
        var aggregatedArrears = arrearsItems
                                .GroupBy(a => new { a.ComponentId, a.ComponentName, a.ComponentType })
                                .Select(g => new ArrearsCalculationResultItem(
                                    g.Key.ComponentId,
                                    g.Key.ComponentName,
                                    g.Key.ComponentType,
                                    g.Sum(x => x.ArrearsAmount)))
                                .Where(a => a.ArrearsAmount != 0) // Filter out zeroes
                                .ToList();

        return aggregatedArrears;
    }
}