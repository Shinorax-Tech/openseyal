using Seyal.Domain.Entities.Statutory;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Services.Payroll;

// --- DTOs ---

public record EpfCalculationResult(decimal EmployeeContribution,
                                   decimal EmployerEpfContribution,
                                   decimal EmployerEpsContribution,
                                   decimal EdliContribution,
                                   decimal AdminCharges);

public record EsiCalculationResult(decimal EmployeeContribution,
                                   decimal EmployerContribution);

public record PtCalculationResult(decimal DeductionAmount);

public record LwfCalculationResult(decimal EmployeeContribution, decimal EmployerContribution);

// --- Interface ---

public interface IStatutoryCalculationService
{
    EpfCalculationResult CalculateEpf(decimal epfWage,
                                      decimal actualDays,
                                      decimal paidDays,
                                      int employeeAge,
                                      EpfConfiguration config);

    EsiCalculationResult CalculateEsi(decimal grossWage,
                                      bool isEsiContinuedFromPreviousMonth,
                                      EsiConfiguration config);

    PtCalculationResult CalculateProfessionalTax(decimal grossWage,
                                                 string currentMonth,
                                                 bool isFemale,
                                                 ProfessionalTaxConfiguration? config);

    LwfCalculationResult CalculateLwf(bool isLwfDeductionMonth,
                                      LabourWelfareFundConfiguration? config);
}

// --- Implementation ---

public class StatutoryCalculationService : IStatutoryCalculationService
{
    public EpfCalculationResult CalculateEpf(decimal epfWage,
                                             decimal actualDays,
                                             decimal paidDays,
                                             int employeeAge,
                                             EpfConfiguration config)
    {
        if (!config.IsActive)
            return new(0, 0, 0, 0, 0);

        var cappedWage = epfWage;

        // Apply 15k Ceiling if configured
        if (config.IsEmployeeRestrictedBasicEnabled || config.IsEmployerRestrictedBasicEnabled)
        {
            var ceilingLimit = 15000m;

            // Scale down the 15k limit if the employee had LOP (Loss of Pay)
            if (config.CanProRateRestrictedBasic && actualDays > 0)
            {
                var prorationFactor = paidDays / actualDays;
                ceilingLimit = Math.Round(15000m * prorationFactor, 2);
            }

            cappedWage = Math.Min(epfWage, ceilingLimit);
        }

        // Employee Contribution
        var eeContribution = Math.Round(
            cappedWage * (config.EpfEmployeeContributionRate / 100m),
            0,
            MidpointRounding.AwayFromZero);

        // EPS Wage is strictly capped at 15,000 (scaled by LOP if proration is enabled), regardless of Employer's choice to pay EPF on full basic.
        var maxEpsWage = 15000m;

        if (config.CanProRateRestrictedBasic && actualDays > 0)
        {
            var prorationFactor = paidDays / actualDays;
            maxEpsWage = Math.Round(15000m * prorationFactor, 2);
        }

        var epsWage = Math.Min(epfWage, maxEpsWage);

        // Employer Contributions (EPS & EPF)
        decimal erEpsContribution;
        decimal erEpfContribution;

        // If >= 58, EPS usually drops to 0 and EPF takes the full 12%
        if (employeeAge >= config.EpsSeniorCategoryAge)
        {
            erEpsContribution = Math.Round(
                epsWage * (config.EpsEmployerContributionForSeniorCategoryRate / 100m),
                0,
                MidpointRounding.AwayFromZero);
            var totalErContribution = Math.Round(
                cappedWage *
                ((config.EpfEmployerContributionForSeniorCategoryRate +
                  config.EpsEmployerContributionForSeniorCategoryRate) /
                 100m),
                0,
                MidpointRounding.AwayFromZero);
            erEpfContribution = totalErContribution - erEpsContribution;
        }
        else
        {
            erEpsContribution = Math.Round(
                epsWage * (config.EpsEmployerContributionRate / 100m),
                0,
                MidpointRounding.AwayFromZero);
            var totalErContribution = Math.Round(
                cappedWage * ((config.EpfEmployerContributionRate + config.EpsEmployerContributionRate) / 100m),
                0,
                MidpointRounding.AwayFromZero);
            erEpfContribution = totalErContribution - erEpsContribution;
        }

        // Admin & EDLI Charges
        var adminCharges = Math.Round(
            cappedWage * (config.EpfAdminChargesEmployerContributionRate / 100m),
            0,
            MidpointRounding.AwayFromZero);
        var edliContribution = Math.Round(
            cappedWage * (config.EdliEmployerContributionRate / 100m),
            0,
            MidpointRounding.AwayFromZero);

        return new(
            eeContribution,
            erEpfContribution,
            erEpsContribution,
            edliContribution,
            adminCharges);
    }

    public EsiCalculationResult CalculateEsi(decimal grossWage,
                                             bool isEsiContinuedFromPreviousMonth,
                                             EsiConfiguration config)
    {
        if (!config.IsActive)
            return new(0, 0);

        // ESI Rule: If Gross is <= 21k, deduct. 
        // ESI Rule: If Gross > 21k BUT they were eligible in the previous month of the same contribution cycle (Apr-Sep or Oct-Mar), continue deducting.
        if (grossWage <= 21000m || isEsiContinuedFromPreviousMonth)
        {
            // ESI legally requires rounding UP (Ceiling) to the nearest integer
            var eeContribution = Math.Ceiling(grossWage * (config.EmployeeContributionRate / 100m));
            var erContribution = Math.Ceiling(grossWage * (config.EmployerContributionRate / 100m));

            return new(eeContribution, erContribution);
        }

        return new(0, 0);
    }

    public PtCalculationResult CalculateProfessionalTax(decimal grossWage,
                                                        string currentMonth,
                                                        bool isFemale,
                                                        ProfessionalTaxConfiguration? config)
    {
        if (config == null || !config.IsProfessionalTaxSupported || config.Slabs.Count == 0)
            return new(0);

        var applicableSlab = config.Slabs.FirstOrDefault(s =>
            grossWage >= s.StartAmount && grossWage <= s.EndAmount);

        if (applicableSlab == null)
            return new(0);

        if (isFemale && applicableSlab.IsFemaleExempted)
            return new(0);

        // Check if deduction is applicable this month (e.g. TN only deducts in August and February)
        if (applicableSlab.DeductionMonths.Length > 0 &&
            !applicableSlab.DeductionMonths.Contains(currentMonth, StringComparer.OrdinalIgnoreCase))
            return new(0);

        return new(applicableSlab.PayAmount);
    }

    public LwfCalculationResult CalculateLwf(bool isLwfDeductionMonth,
                                             LabourWelfareFundConfiguration? config)
    {
        if (config == null || config.Status == ComponentStatus.Inactive || !isLwfDeductionMonth)
            return new(0, 0);

        return new(config.EmployeeContributionAmount, config.EmployerContributionAmount);
    }
}