using Seyal.Domain.Entities.Investments;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Services.Payroll;

public record TdsCalculationContext(TaxRegime Regime,
                                    int EmployeeAge,
                                    decimal ProjectedAnnualGross,
                                    decimal ProjectedAnnualBasic, // Needed for HRA & 80CCD(2) limits
                                    decimal ProjectedAnnualHra,   // Needed for HRA exemption
                                    decimal ProjectedAnnualProfessionalTax,
                                    decimal YtdTaxPaid,
                                    int RemainingPayPeriods,
                                    List<InvestmentDeclarationItem> ApprovedInvestments,
                                    decimal EmployerNpsContribution // 80CCD(2)
);

public interface ITdsProjectionService
{
    decimal CalculateMonthlyTds(TdsCalculationContext context);
}

public class TdsProjectionService : ITdsProjectionService
{
    public decimal CalculateMonthlyTds(TdsCalculationContext context)
    {
        if (context.RemainingPayPeriods <= 0)
            return 0m;

        // Standard Deduction: 75,000 for New Regime (AY 2026-27), 50,000 for Old.
        var standardDeduction = context.Regime == TaxRegime.India_New_2026 ? 75000m : 50000m;

        // Calculate House Property Loss (capped at 2L for Old, 0 for New)
        var housePropertyLoss = CalculateHousePropertyLoss(context);

        // Adjust Gross Income (Gross - PT - House Property Loss)
        var adjustedGrossIncome =
            context.ProjectedAnnualGross - context.ProjectedAnnualProfessionalTax - housePropertyLoss;

        // Calculate Chapter VI-A Deductions based on Regime
        var chapterViADeductions = context.Regime == TaxRegime.India_Old_2026
                                       ? CalculateOldRegimeDeductions(context, housePropertyLoss)
                                       : CalculateNewRegimeDeductions(context);

        // Section 10(13A): House Rent Allowance (HRA) Exemption
        var hraExemption = 0m;

        if (context is { Regime: TaxRegime.India_Old_2026, ProjectedAnnualHra: > 0 })
        {
            var rentReceipts = context.ApprovedInvestments
                                      .Where(i => i.InvestmentType == InvestmentType.RentReceiptsForHra)
                                      .Sum(i => i.ApprovedAmount);

            if (rentReceipts > 0)
            {
                // Rule: Min of (1) Actual HRA, (2) Rent Paid - 10% Basic, (3) 50% Basic (assuming Metro for safety/simplicity)
                var rentMinus10PercentBasic = Math.Max(0m, rentReceipts - 0.10m * context.ProjectedAnnualBasic);
                var percentageOfBasic = 0.50m * context.ProjectedAnnualBasic;

                hraExemption = Math.Min(
                    context.ProjectedAnnualHra,
                    Math.Min(rentMinus10PercentBasic, percentageOfBasic));
            }
        }

        // Calculate Net Taxable Income
        var netTaxableIncome = adjustedGrossIncome - standardDeduction - chapterViADeductions - hraExemption;

        if (netTaxableIncome <= 0)
            return 0m;

        // Calculate Base Tax from Slabs
        var baseTax = CalculateSlabTax(netTaxableIncome, context.Regime, context.EmployeeAge);

        // Apply 87A Rebate
        baseTax = Apply87ARebate(baseTax, netTaxableIncome, context.Regime);

        // Apply Surcharge with exact Marginal Relief rules
        var taxWithSurcharge =
            ApplySurchargeWithMarginalRelief(baseTax, netTaxableIncome, context.Regime, context.EmployeeAge);

        // Apply 4% Health & Education Cess
        var totalAnnualTax = taxWithSurcharge > 0
                                 ? taxWithSurcharge + taxWithSurcharge * 0.04m
                                 : 0m;

        // Section 89(1): Arrears Relief. This is a tax relief applied to the final calculated tax liability.
        var relief89 = context.ApprovedInvestments
                              .Where(i => i.InvestmentType == InvestmentType.ReliefUnderSection89)
                              .Sum(i => i.ApprovedAmount);

        totalAnnualTax = Math.Max(0m, totalAnnualTax - relief89);

        // Calculate remaining monthly TDS
        var remainingTaxToCollect = totalAnnualTax - context.YtdTaxPaid;

        if (remainingTaxToCollect <= 0)
            return 0m;

        return Math.Round(remainingTaxToCollect / context.RemainingPayPeriods, 2);
    }

    private static decimal CalculateHousePropertyLoss(TdsCalculationContext ctx)
    {
        // New Regime does not allow set-off of house property loss against salary income
        if (ctx.Regime == TaxRegime.India_New_2026)
            return 0m;

        var selfOccupiedInterest = ctx.ApprovedInvestments
                                      .Where(i => i.InvestmentType == InvestmentType.HomeLoanInterestSelfOccupied)
                                      .Sum(i => i.ApprovedAmount);

        var letOutInterest = ctx.ApprovedInvestments
                                .Where(i => i.InvestmentType == InvestmentType.HomeLoanInterestLetOut)
                                .Sum(i => i.ApprovedAmount);

        // Self-occupied is capped internally at 2,00,000
        var allowedSelfOccupied = Math.Min(selfOccupiedInterest, 200000m);
        var totalLoss = allowedSelfOccupied + letOutInterest;

        // The maximum loss allowed to be set off against OTHER heads (like Salary) is capped at 2,00,000 across all properties combined.
        // Any remaining loss must be carried forward by the employee during ITR filing.
        return Math.Min(totalLoss, 200000m);
    }

    private static decimal CalculateOldRegimeDeductions(TdsCalculationContext ctx, decimal housePropertyLoss)
    {
        var totalDeduction = 0m;

        // Section 80C, 80CCC, 80CCD(1): Combined Cap at 1,50,000
        var sum80C = ctx.ApprovedInvestments
                        .Where(i => i.SectionCategory == SectionCategory.Section80C)
                        .Sum(i => i.ApprovedAmount);
        totalDeduction += Math.Min(sum80C, 150000m);

        // Section 80CCD(1B): NPS Tier 1 Voluntary Contribution (Cap at 50,000)
        var sum80Ccd1B = ctx.ApprovedInvestments
                            .Where(i => i.InvestmentType == InvestmentType.NpsTier1)
                            .Sum(i => i.ApprovedAmount);
        totalDeduction += Math.Min(sum80Ccd1B, 50000m);

        // Section 80D: Health Insurance
        var medicalSelf = ctx.ApprovedInvestments.Where(i => i.InvestmentType == InvestmentType.MediclaimSelf)
                             .Sum(i => i.ApprovedAmount);
        var medicalSelfSenior = ctx.ApprovedInvestments
                                   .Where(i => i.InvestmentType == InvestmentType.MediclaimSelfSenior)
                                   .Sum(i => i.ApprovedAmount);
        var medicalParent = ctx.ApprovedInvestments.Where(i => i.InvestmentType == InvestmentType.MediclaimSelfParents)
                               .Sum(i => i.ApprovedAmount);
        var medicalParentSenior = ctx.ApprovedInvestments
                                     .Where(i => i.InvestmentType == InvestmentType.MediclaimSelfParentsSenior)
                                     .Sum(i => i.ApprovedAmount);

        var prevHealth = ctx.ApprovedInvestments.Where(i => i.InvestmentType == InvestmentType.PreventiveHealthCheckup)
                            .Sum(i => i.ApprovedAmount);
        var prevHealthParent = ctx.ApprovedInvestments
                                  .Where(i => i.InvestmentType == InvestmentType.PreventiveHealthCheckupParents)
                                  .Sum(i => i.ApprovedAmount);

        // Limits based on age
        var selfLimit = ctx.EmployeeAge >= 60 ? 50000m : 25000m;
        var parentLimit = medicalParentSenior > 0 ? 50000m : 25000m;

        var totalMedicalSelf = medicalSelf + medicalSelfSenior;
        var totalMedicalParent = medicalParent + medicalParentSenior;

        // Calculate available room before applying preventive health
        var selfRoom = Math.Max(0m, selfLimit - totalMedicalSelf);
        var parentRoom = Math.Max(0m, parentLimit - totalMedicalParent);

        // Cap total preventive health at 5k across the board
        var availablePrevHealth = Math.Min(prevHealth + prevHealthParent, 5000m);

        // Allocate to self bucket first
        var allocatedToSelf = Math.Min(availablePrevHealth, selfRoom);
        availablePrevHealth -= allocatedToSelf;

        // Allocate any remaining preventive health to parent bucket
        var allocatedToParent = Math.Min(availablePrevHealth, parentRoom);

        totalDeduction += Math.Min(totalMedicalSelf + allocatedToSelf, selfLimit);
        totalDeduction += Math.Min(totalMedicalParent + allocatedToParent, parentLimit);

        // Section 80DD: Dependent Disability (75k normal, 1.25L severe)
        var ddNormal = ctx.ApprovedInvestments.Where(i => i.InvestmentType == InvestmentType.TreatDisability)
                          .Sum(i => i.ApprovedAmount);
        var ddSevere = ctx.ApprovedInvestments.Where(i => i.InvestmentType == InvestmentType.TreatDisabilitySevere)
                          .Sum(i => i.ApprovedAmount);
        if (ddSevere > 0)
            totalDeduction += 125000m; // Flat deduction regardless of expense
        else if (ddNormal > 0)
            totalDeduction += 75000m;

        // Section 80U: Self Disability (75k normal, 1.25L severe)
        var uNormal = ctx.ApprovedInvestments.Where(i => i.InvestmentType == InvestmentType.SelfDisability)
                         .Sum(i => i.ApprovedAmount);
        var uSevere = ctx.ApprovedInvestments.Where(i => i.InvestmentType == InvestmentType.SelfDisabilitySevere)
                         .Sum(i => i.ApprovedAmount);
        if (uSevere > 0)
            totalDeduction += 125000m;
        else if (uNormal > 0)
            totalDeduction += 75000m;

        // Section 80DDB: Medical Expenditure (40k normal, 1L senior)
        var ddbNormal = ctx.ApprovedInvestments.Where(i => i.InvestmentType == InvestmentType.MedicalExp)
                           .Sum(i => i.ApprovedAmount);
        var ddbSenior = ctx.ApprovedInvestments
                           .Where(i => i.InvestmentType == InvestmentType.MedicalExpSenior ||
                                       i.InvestmentType == InvestmentType.MedicalExpSuperSenior)
                           .Sum(i => i.ApprovedAmount);
        if (ddbSenior > 0)
            totalDeduction += Math.Min(ddbSenior, 100000m);
        else if (ddbNormal > 0)
            totalDeduction += Math.Min(ddbNormal, 40000m);

        // Section 80E: Higher Education Loan (100% deduction on interest)
        totalDeduction += ctx.ApprovedInvestments
                             .Where(i => i.InvestmentType == InvestmentType.HigherEducationLoanInterest)
                             .Sum(i => i.ApprovedAmount);

        // Section 80EE / 80EEA: First Home Loan / Affordable Housing
        // Rule: Only applicable if 24(b) limit is exhausted. Mutually exclusive.
        var selfOccupiedInterest = ctx.ApprovedInvestments
                                      .Where(i => i.InvestmentType == InvestmentType.HomeLoanInterestSelfOccupied)
                                      .Sum(i => i.ApprovedAmount);

        if (selfOccupiedInterest >= 200000m)
        {
            var eeInterest = ctx.ApprovedInvestments
                                .Where(i => i.InvestmentType == InvestmentType.FirstHomeLoanInterest)
                                .Sum(i => i.ApprovedAmount);

            if (eeInterest > 0)
                totalDeduction += Math.Min(eeInterest, 50000m);
            else
            {
                var eeaInterest = ctx.ApprovedInvestments
                                     .Where(i => i.InvestmentType == InvestmentType.AffordableHousingLoanInterest)
                                     .Sum(i => i.ApprovedAmount);
                totalDeduction += Math.Min(eeaInterest, 150000m);
            }
        }

        // Section 80EEB: Electric Vehicle (cap 1.5L)
        var eebInterest = ctx.ApprovedInvestments
                             .Where(i => i.InvestmentType == InvestmentType.ElectricVehicleLoanInterest)
                             .Sum(i => i.ApprovedAmount);
        totalDeduction += Math.Min(eebInterest, 150000m);

        // Section 80G / 80GGC: Donations
        totalDeduction += ctx.ApprovedInvestments
                             .Where(i => i.InvestmentType == InvestmentType.CharityDonation100Percent ||
                                         i.InvestmentType == InvestmentType.DonationForPoliticalParty)
                             .Sum(i => i.ApprovedAmount);
        totalDeduction += ctx.ApprovedInvestments
                             .Where(i => i.InvestmentType == InvestmentType.CharityDonation50Percent)
                             .Sum(i => i.ApprovedAmount * 0.5m);

        // Section 80GGA: Scientific Research & Rural Development (100% deduction)
        totalDeduction += ctx.ApprovedInvestments
                             .Where(i => i.SectionCategory == SectionCategory.Section80Gga).Sum(i => i.ApprovedAmount);

        // Section 80TTA / 80TTB: Interest
        if (ctx.EmployeeAge >= 60)
        {
            var ttbInterest = ctx.ApprovedInvestments
                                 .Where(i => i.InvestmentType == InvestmentType.DepositInterestSenior)
                                 .Sum(i => i.ApprovedAmount);
            totalDeduction += Math.Min(ttbInterest, 50000m);
        }
        else
        {
            var ttaInterest = ctx.ApprovedInvestments
                                 .Where(i => i.InvestmentType == InvestmentType.SavingsAccountInterest)
                                 .Sum(i => i.ApprovedAmount);
            totalDeduction += Math.Min(ttaInterest, 10000m);
        }

        // Section 80CCH: Agnipath Scheme
        totalDeduction += ctx.ApprovedInvestments.Where(i => i.InvestmentType == InvestmentType.AgniveerCorpusFund)
                             .Sum(i => i.ApprovedAmount);

        // Section 80CCD(2): Employer NPS (Capped at 10% of Basic under Old Regime)
        var maxNpsLimit = 0.10m * ctx.ProjectedAnnualBasic;
        totalDeduction += Math.Min(ctx.EmployerNpsContribution, maxNpsLimit);

        // Section 80GG: House Rent Deduction
        // Must be calculated last because it relies on "Adjusted Total Income" (ATI).
        // Only applicable if no HRA component exists/is being claimed as exempt
        var rentItem = ctx.ApprovedInvestments.FirstOrDefault(i => i.InvestmentType == InvestmentType.HouseRent80GG);

        if (rentItem is not { ApprovedAmount: > 0 } || ctx.ProjectedAnnualHra > 0)
            return totalDeduction;

        // ATI = Gross Income - PT - Standard Deduction - House Property Loss - All Other Chapter VI-A Deductions
        var standardDeduction = 50000m;
        var ati = ctx.ProjectedAnnualGross -
                  ctx.ProjectedAnnualProfessionalTax -
                  standardDeduction -
                  housePropertyLoss -
                  totalDeduction;

        if (ati <= 0)
            return totalDeduction;

        var monthsClaimed = 12; // Default to full year
        if (rentItem.AdditionalDetails.TryGetValue("MonthsClaimed", out var monthsStr) &&
            int.TryParse(monthsStr, out var parsedMonths))
            monthsClaimed = Math.Min(Math.Max(1, parsedMonths), 12);

        var limitA = 5000m * monthsClaimed;
        var limitB = 0.25m * ati;
        var limitC = rentItem.ApprovedAmount - 0.10m * ati;

        if (limitC <= 0)
            return totalDeduction;

        var allowed80Gg = Math.Min(limitA, Math.Min(limitB, limitC));
        totalDeduction += allowed80Gg;

        return totalDeduction;
    }

    private static decimal CalculateNewRegimeDeductions(TdsCalculationContext ctx)
    {
        // 80CCD(2) Employer NPS is capped at 14% of Basic in the New Regime
        var maxNpsLimit = 0.14m * ctx.ProjectedAnnualBasic;
        var totalDeduction = Math.Min(ctx.EmployerNpsContribution, maxNpsLimit);

        // 80CCH Agnipath Scheme
        totalDeduction += ctx.ApprovedInvestments
                             .Where(i => i.InvestmentType == InvestmentType.AgniveerCorpusFund)
                             .Sum(i => i.ApprovedAmount);

        return totalDeduction;
    }

    private static decimal CalculateSlabTax(decimal income, TaxRegime regime, int age)
    {
        if (regime == TaxRegime.India_Old_2026)
        {
            var tax = 0m;
            var exemptionLimit = age >= 80 ? 500000m : age >= 60 ? 300000m : 250000m;

            if (income <= exemptionLimit)
                return tax;

            if (exemptionLimit < 500000m)
            {
                var slab1 = Math.Min(income - exemptionLimit, 500000m - exemptionLimit);
                tax += slab1 * 0.05m;
            }

            if (income <= 500000m)
                return tax;

            var slab2 = Math.Min(income - 500000m, 500000m);
            tax += slab2 * 0.20m;

            if (income <= 1000000m)
                return tax;

            var slab3 = income - 1000000m;
            tax += slab3 * 0.30m;

            return tax;
        }
        else // India_New_2026
        {
            var tax = 0m;

            if (income <= 400000m)
                return tax;

            var slab2 = Math.Min(income - 400000m, 400000m);
            tax += slab2 * 0.05m;

            if (income <= 800000m)
                return tax;

            var slab3 = Math.Min(income - 800000m, 400000m);
            tax += slab3 * 0.10m;

            if (income <= 1200000m)
                return tax;

            var slab4 = Math.Min(income - 1200000m, 400000m);
            tax += slab4 * 0.15m;

            if (income <= 1600000m)
                return tax;

            var slab5 = Math.Min(income - 1600000m, 400000m);
            tax += slab5 * 0.20m;

            if (income <= 2000000m)
                return tax;

            var slab6 = Math.Min(income - 2000000m, 400000m);
            tax += slab6 * 0.25m;

            if (income <= 2400000m)
                return tax;

            var slab7 = income - 2400000m;
            tax += slab7 * 0.30m;

            return tax;
        }
    }

    private static decimal Apply87ARebate(decimal baseTax, decimal netTaxableIncome, TaxRegime regime)
    {
        if (baseTax <= 0)
            return 0m;

        if (regime == TaxRegime.India_Old_2026)
        {
            if (netTaxableIncome <= 500000m)
                return Math.Max(0m, baseTax - 12500m);
        }
        else // India_New_2026
        {
            if (netTaxableIncome <= 1200000m)
                return 0m; // Fully rebated if <= 1.2M

            var excessIncome = netTaxableIncome - 1200000m;

            if (baseTax > excessIncome)
                return excessIncome; // Marginal relief caps the tax at the excess income amount
        }

        return baseTax; // No rebate above bounds
    }

    private static decimal ApplySurchargeWithMarginalRelief(decimal baseTax,
                                                            decimal netTaxableIncome,
                                                            TaxRegime regime,
                                                            int age)
    {
        if (netTaxableIncome <= 5000000m)
            return baseTax;

        decimal surchargeRate;
        decimal threshold;
        decimal prevThresholdTaxAndSurcharge;

        switch (netTaxableIncome)
        {
            case <= 10000000m:
                surchargeRate = 0.10m;
                threshold = 5000000m;
                prevThresholdTaxAndSurcharge = CalculateSlabTax(threshold, regime, age); // Surcharge is 0% at 50L

                break;
            case <= 20000000m:
            {
                surchargeRate = 0.15m;
                threshold = 10000000m;
                var taxAtThreshold = CalculateSlabTax(threshold, regime, age);
                prevThresholdTaxAndSurcharge = taxAtThreshold + taxAtThreshold * 0.10m;

                break;
            }
            case <= 50000000m:
            {
                surchargeRate = 0.25m;
                threshold = 20000000m;
                var taxAtThreshold = CalculateSlabTax(threshold, regime, age);
                prevThresholdTaxAndSurcharge = taxAtThreshold + taxAtThreshold * 0.15m;

                break;
            }
            default:
            {
                surchargeRate = regime == TaxRegime.India_New_2026 ? 0.25m : 0.37m;
                threshold = 50000000m;
                var taxAtThreshold = CalculateSlabTax(threshold, regime, age);
                prevThresholdTaxAndSurcharge = taxAtThreshold + taxAtThreshold * 0.25m;

                break;
            }
        }

        var taxWithSurcharge = baseTax + baseTax * surchargeRate;

        // Mathematical Law of Surcharge Marginal Relief in India:
        // Total Tax Payable = MIN( Tax on Current Income + Surcharge, Tax on Threshold Limit + Surcharge on Threshold Limit + (Current Income - Threshold Limit) )
        var maxAllowedTax = prevThresholdTaxAndSurcharge + (netTaxableIncome - threshold);

        return Math.Min(taxWithSurcharge, maxAllowedTax);
    }
}