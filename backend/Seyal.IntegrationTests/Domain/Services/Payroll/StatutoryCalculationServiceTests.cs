using Seyal.Domain.Entities.Statutory;
using Seyal.Domain.Enums;
using Seyal.Domain.Services.Payroll;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services.Payroll;

public class StatutoryCalculationServiceTests
{
    private readonly StatutoryCalculationService _sut = new();

#region EPF Tests

    [Fact]
    public void CalculateEpf_NoRestrictions_CalculatesOnFullWage()
    {
        // Arrange
        var config = new EpfConfiguration
        {
            IsActive = true,
            EpfEmployeeContributionRate = 12.0m,
            EpfEmployerContributionRate = 3.67m,
            EpsEmployerContributionRate = 8.33m,
            EpfAdminChargesEmployerContributionRate = 0.5m,
            EdliEmployerContributionRate = 0.5m,
            EpsSeniorCategoryAge = 58,
            IsEmployeeRestrictedBasicEnabled = false,
            IsEmployerRestrictedBasicEnabled = false
        };

        // Act - Wage 10,000, 30 days actual, 30 days paid, age 30
        var result = _sut.CalculateEpf(10000m, 30m, 30m, 30, config);

        // Assert
        Assert.Equal(1200m, result.EmployeeContribution);   // 12% of 10k
        Assert.Equal(833m, result.EmployerEpsContribution); // 8.33% of 10k (Rounded away from zero)
        Assert.Equal(367m, result.EmployerEpfContribution); // Total 12% ER (1200) - EPS (833) = 367
        Assert.Equal(50m, result.EdliContribution);         // 0.5% of 10k
        Assert.Equal(50m, result.AdminCharges);             // 0.5% of 10k
    }

    [Fact]
    public void CalculateEpf_RestrictedBasicEnabled_CapsAt15000()
    {
        // Arrange
        var config = new EpfConfiguration
        {
            IsActive = true,
            EpfEmployeeContributionRate = 12.0m,
            EpfEmployerContributionRate = 3.67m,
            EpsEmployerContributionRate = 8.33m,
            EpfAdminChargesEmployerContributionRate = 0.5m,
            EdliEmployerContributionRate = 0.5m,
            EpsSeniorCategoryAge = 58,
            IsEmployeeRestrictedBasicEnabled = true, // Capped at 15k
            IsEmployerRestrictedBasicEnabled = true
        };

        // Act - Wage 50,000
        var result = _sut.CalculateEpf(50000m, 31m, 31m, 40, config);

        // Assert - Should calculate based on 15,000
        Assert.Equal(1800m, result.EmployeeContribution);    // 12% of 15k
        Assert.Equal(1250m, result.EmployerEpsContribution); // 8.33% of 15k = 1249.5 -> 1250
        Assert.Equal(550m, result.EmployerEpfContribution);  // Total 12% ER (1800) - 1250 = 550
        Assert.Equal(75m, result.EdliContribution);          // 0.5% of 15k
        Assert.Equal(75m, result.AdminCharges);              // 0.5% of 15k
    }

    [Fact]
    public void CalculateEpf_RestrictedBasicWithLopProration_ScalesCeilingCorrectly()
    {
        // Arrange
        var config = new EpfConfiguration
        {
            IsActive = true,
            EpfEmployeeContributionRate = 12.0m,
            EpfEmployerContributionRate = 3.67m,
            EpsEmployerContributionRate = 8.33m,
            EpfAdminChargesEmployerContributionRate = 0.5m,
            EdliEmployerContributionRate = 0.5m,
            EpsSeniorCategoryAge = 58,
            IsEmployeeRestrictedBasicEnabled = true,
            IsEmployerRestrictedBasicEnabled = true,
            CanProRateRestrictedBasic = true // Ceiling should drop based on LOP
        };

        // Act - Wage 50,000, 30 days in month, 15 paid days (half month LOP)
        // Prorated ceiling = 15,000 * (15/30) = 7,500
        var result = _sut.CalculateEpf(50000m, 30m, 15m, 30, config);

        // Assert - Should calculate based on 7,500
        Assert.Equal(900m, result.EmployeeContribution);    // 12% of 7500
        Assert.Equal(625m, result.EmployerEpsContribution); // 8.33% of 7500 = 624.75 -> 625
        Assert.Equal(275m, result.EmployerEpfContribution); // 900 - 625 = 275
        Assert.Equal(38m, result.EdliContribution);         // 0.5% of 7500 = 37.5 -> 38
        Assert.Equal(38m, result.AdminCharges);             // 0.5% of 7500 = 37.5 -> 38
    }

    [Fact]
    public void CalculateEpf_SeniorCitizen_RoutesFullErContributionToEpf()
    {
        // Arrange
        var config = new EpfConfiguration
        {
            IsActive = true,
            EpfEmployeeContributionRate = 12.0m,
            EpfEmployerContributionRate = 3.67m,                  // Standard ER
            EpsEmployerContributionRate = 8.33m,                  // Standard EPS
            EpfEmployerContributionForSeniorCategoryRate = 12.0m, // Senior ER
            EpsEmployerContributionForSeniorCategoryRate = 0.0m,  // Senior EPS
            EpfAdminChargesEmployerContributionRate = 0.5m,
            EdliEmployerContributionRate = 0.5m,
            EpsSeniorCategoryAge = 58,
            IsEmployeeRestrictedBasicEnabled = false,
            IsEmployerRestrictedBasicEnabled = false
        };

        // Act - Age 59 (>= 58)
        var result = _sut.CalculateEpf(10000m, 30m, 30m, 59, config);

        // Assert
        Assert.Equal(1200m, result.EmployeeContribution);
        Assert.Equal(0m, result.EmployerEpsContribution);    // EPS drops to 0
        Assert.Equal(1200m, result.EmployerEpfContribution); // Full 12% routes to EPF
        Assert.Equal(50m, result.EdliContribution);
        Assert.Equal(50m, result.AdminCharges);
    }

    [Fact]
    public void CalculateEpf_InactiveConfig_ReturnsZero()
    {
        // Arrange
        var config = new EpfConfiguration { IsActive = false };

        // Act
        var result = _sut.CalculateEpf(10000m, 30m, 30m, 30, config);

        // Assert
        Assert.Equal(0m, result.EmployeeContribution);
        Assert.Equal(0m, result.EmployerEpfContribution);
        Assert.Equal(0m, result.EmployerEpsContribution);
        Assert.Equal(0m, result.EdliContribution);
        Assert.Equal(0m, result.AdminCharges);
    }

    [Fact]
    public void CalculateEpf_EpsIsStrictlyCappedAt15k_RegardlessOfRestrictedBasic()
    {
        // Arrange
        var config = new EpfConfiguration
        {
            IsActive = true,
            EpfEmployeeContributionRate = 12.0m,
            EpfEmployerContributionRate = 3.67m,
            EpsEmployerContributionRate = 8.33m,
            EpfAdminChargesEmployerContributionRate = 0.5m,
            EdliEmployerContributionRate = 0.5m,
            EpsSeniorCategoryAge = 58,
            IsEmployeeRestrictedBasicEnabled = false,
            IsEmployerRestrictedBasicEnabled = false // Employer pays EPF on full 50k
        };

        // Act - Wage 50,000
        var result = _sut.CalculateEpf(50000m, 30m, 30m, 30, config);

        // Assert
        Assert.Equal(6000m, result.EmployeeContribution);    // 12% of 50k
        Assert.Equal(1250m, result.EmployerEpsContribution); // EPS capped at 15k! 8.33% of 15k = 1250
        Assert.Equal(4750m, result.EmployerEpfContribution); // Total ER 12% on 50k (6000) - EPS (1250) = 4750
        Assert.Equal(250m, result.EdliContribution);         // 0.5% of 50k
        Assert.Equal(250m, result.AdminCharges);             // 0.5% of 50k
    }

    [Fact]
    public void CalculateEpf_ZeroActualDays_DoesNotThrowDivideByZero()
    {
        // Arrange
        var config = new EpfConfiguration
        {
            IsActive = true,
            IsEmployeeRestrictedBasicEnabled = true,
            CanProRateRestrictedBasic = true
        };

        // Act - 0 actual days
        var exception = Record.Exception(() => _sut.CalculateEpf(0m, 0m, 0m, 30, config));

        // Assert
        Assert.Null(exception); // Should not throw DivideByZeroException
    }

    [Fact]
    public void CalculateEpf_AsymmetricRestrictedBasic_AppliesCeilingToBoth()
    {
        // Arrange
        var config = new EpfConfiguration
        {
            IsActive = true,
            EpfEmployeeContributionRate = 12.0m,
            EpfEmployerContributionRate = 3.67m,
            EpsEmployerContributionRate = 8.33m,
            EpfAdminChargesEmployerContributionRate = 0.5m,
            EdliEmployerContributionRate = 0.5m,
            EpsSeniorCategoryAge = 58,
            IsEmployeeRestrictedBasicEnabled = true, // True for EE
            IsEmployerRestrictedBasicEnabled = false // False for ER
        };

        // Act - Wage 50,000
        var result = _sut.CalculateEpf(50000m, 30m, 30m, 30, config);

        // Assert - Code logic dictates if EITHER is true, cappedWage = 15k for everything
        Assert.Equal(1800m, result.EmployeeContribution);    // 12% of 15k
        Assert.Equal(1250m, result.EmployerEpsContribution); // 8.33% of 15k
        Assert.Equal(550m, result.EmployerEpfContribution);  // 12% of 15k - 1250
    }

#endregion

#region ESI Tests

    [Fact]
    public void CalculateEsi_WageUnderThreshold_CalculatesWithCeiling()
    {
        // Arrange
        var config = new EsiConfiguration
        {
            IsActive = true,
            EmployeeContributionRate = 0.75m,
            EmployerContributionRate = 3.25m
        };

        // Act - Wage 15,000 (<= 21,000)
        var result = _sut.CalculateEsi(15000m, false, config);

        // Assert - ESI must round UP to the nearest integer
        Assert.Equal(113m, result.EmployeeContribution); // 15000 * 0.0075 = 112.5 -> Ceiling = 113
        Assert.Equal(488m, result.EmployerContribution); // 15000 * 0.0325 = 487.5 -> Ceiling = 488
    }

    [Fact]
    public void CalculateEsi_WageOverThreshold_ReturnsZero()
    {
        // Arrange
        var config = new EsiConfiguration
        {
            IsActive = true,
            EmployeeContributionRate = 0.75m,
            EmployerContributionRate = 3.25m
        };

        // Act - Wage 25,000 (> 21,000 threshold)
        var result = _sut.CalculateEsi(25000m, false, config);

        // Assert
        Assert.Equal(0m, result.EmployeeContribution);
        Assert.Equal(0m, result.EmployerContribution);
    }

    [Fact]
    public void CalculateEsi_WageOverThresholdButContinued_CalculatesWithCeiling()
    {
        // Arrange
        var config = new EsiConfiguration
        {
            IsActive = true,
            EmployeeContributionRate = 0.75m,
            EmployerContributionRate = 3.25m
        };

        // Act - Wage 25,000, but carried over from previous eligible month in the block
        var result = _sut.CalculateEsi(25000m, true, config);

        // Assert
        Assert.Equal(188m, result.EmployeeContribution); // 25000 * 0.0075 = 187.5 -> Ceiling = 188
        Assert.Equal(813m, result.EmployerContribution); // 25000 * 0.0325 = 812.5 -> Ceiling = 813
    }

    [Fact]
    public void CalculateEsi_InactiveConfig_ReturnsZero()
    {
        // Arrange
        var config = new EsiConfiguration { IsActive = false };

        // Act
        var result = _sut.CalculateEsi(15000m, false, config);

        // Assert
        Assert.Equal(0m, result.EmployeeContribution);
        Assert.Equal(0m, result.EmployerContribution);
    }

    [Fact]
    public void CalculateEsi_ExactThresholdBoundary_CalculatesSuccessfully()
    {
        // Arrange
        var config = new EsiConfiguration
        {
            IsActive = true,
            EmployeeContributionRate = 0.75m,
            EmployerContributionRate = 3.25m
        };

        // Act - Exactly 21,000
        var result = _sut.CalculateEsi(21000m, false, config);

        // Assert
        Assert.Equal(158m, result.EmployeeContribution); // 21000 * 0.0075 = 157.5 -> 158
        Assert.Equal(683m, result.EmployerContribution); // 21000 * 0.0325 = 682.5 -> 683
    }

    [Fact]
    public void CalculateEsi_TinyAmounts_CeilingRoundsUpToOne()
    {
        // Arrange
        var config = new EsiConfiguration
        {
            IsActive = true,
            EmployeeContributionRate = 0.75m,
            EmployerContributionRate = 3.25m
        };

        // Act - Wage 100
        var result = _sut.CalculateEsi(100m, false, config);

        // Assert - Ensure Math.Ceiling is used, not Math.Round
        Assert.Equal(1m, result.EmployeeContribution); // 100 * 0.0075 = 0.75 -> 1
        Assert.Equal(4m, result.EmployerContribution); // 100 * 0.0325 = 3.25 -> 4
    }

#endregion

#region Professional Tax (PT) Tests

    [Fact]
    public void CalculateProfessionalTax_BasicSlabMatch_ReturnsCorrectAmount()
    {
        // Arrange
        var config = new ProfessionalTaxConfiguration
        {
            IsProfessionalTaxSupported = true,
            Slabs =
            [
                new() { StartAmount = 0m, EndAmount = 14999m, PayAmount = 0m, DeductionMonths = [] },
                new() { StartAmount = 15000m, EndAmount = 25000m, PayAmount = 200m, DeductionMonths = [] }
            ]
        };

        // Act
        var result = _sut.CalculateProfessionalTax(20000m, "April", false, config);

        // Assert
        Assert.Equal(200m, result.DeductionAmount);
    }

    [Fact]
    public void CalculateProfessionalTax_FemaleExemption_ReturnsZero()
    {
        // Arrange
        var config = new ProfessionalTaxConfiguration
        {
            IsProfessionalTaxSupported = true,
            Slabs =
            [
                new()
                {
                    StartAmount = 15000m,
                    EndAmount = 25000m,
                    PayAmount = 200m,
                    IsFemaleExempted = true,
                    DeductionMonths = []
                }
            ]
        };

        // Act - Wage 20,000, IsFemale = true
        var result = _sut.CalculateProfessionalTax(20000m, "April", true, config);

        // Assert
        Assert.Equal(0m, result.DeductionAmount);
    }

    [Fact]
    public void CalculateProfessionalTax_SpecificDeductionMonths_OnlyDeductsInTargetMonth()
    {
        // Arrange
        var config = new ProfessionalTaxConfiguration
        {
            IsProfessionalTaxSupported = true,
            Slabs =
            [
                new()
                {
                    StartAmount = 25001m,
                    EndAmount = 999999m,
                    PayAmount = 1250m,
                    DeductionMonths = ["August", "February"]
                }
            ]
        };

        // Act - Try a non-deduction month
        var resultJuly = _sut.CalculateProfessionalTax(30000m, "July", false, config);

        // Act - Try a valid deduction month
        var resultAugust = _sut.CalculateProfessionalTax(30000m, "August", false, config);

        // Assert
        Assert.Equal(0m, resultJuly.DeductionAmount);
        Assert.Equal(1250m, resultAugust.DeductionAmount);
    }

    [Fact]
    public void CalculateProfessionalTax_NullConfigOrNotSupported_ReturnsZero()
    {
        // Arrange
        var unsupportedConfig = new ProfessionalTaxConfiguration { IsProfessionalTaxSupported = false };

        // Act
        var nullResult = _sut.CalculateProfessionalTax(20000m, "April", false, null);
        var unsupportedResult = _sut.CalculateProfessionalTax(20000m, "April", false, unsupportedConfig);

        // Assert
        Assert.Equal(0m, nullResult.DeductionAmount);
        Assert.Equal(0m, unsupportedResult.DeductionAmount);
    }

    [Fact]
    public void CalculateProfessionalTax_EmptySlabs_ReturnsZero()
    {
        // Arrange
        var config = new ProfessionalTaxConfiguration
        {
            IsProfessionalTaxSupported = true,
            Slabs = []
        };

        // Act
        var result = _sut.CalculateProfessionalTax(20000m, "April", false, config);

        // Assert - Shouldn't crash, just returns 0
        Assert.Equal(0m, result.DeductionAmount);
    }

    [Fact]
    public void CalculateProfessionalTax_ExactSlabBoundaries_MatchesCorrectSlab()
    {
        // Arrange
        var config = new ProfessionalTaxConfiguration
        {
            IsProfessionalTaxSupported = true,
            Slabs =
            [
                new() { StartAmount = 0m, EndAmount = 14999m, PayAmount = 0m, DeductionMonths = [] },
                new() { StartAmount = 15000m, EndAmount = 25000m, PayAmount = 200m, DeductionMonths = [] }
            ]
        };

        // Act - Lower bound of the second slab
        var result = _sut.CalculateProfessionalTax(15000m, "April", false, config);

        // Assert
        Assert.Equal(200m, result.DeductionAmount);
    }

    [Fact]
    public void CalculateProfessionalTax_DeductionMonths_IsCaseInsensitive()
    {
        // Arrange
        var config = new ProfessionalTaxConfiguration
        {
            IsProfessionalTaxSupported = true,
            Slabs =
            [
                new()
                {
                    StartAmount = 0m,
                    EndAmount = 999999m,
                    PayAmount = 1250m,
                    DeductionMonths = ["August"]
                }
            ]
        };

        // Act - pass lowercase "august"
        var result = _sut.CalculateProfessionalTax(30000m, "august", false, config);

        // Assert
        Assert.Equal(1250m, result.DeductionAmount);
    }

#endregion

#region Labour Welfare Fund (LWF) Tests

    [Fact]
    public void CalculateLwf_ActiveDeductionMonth_ReturnsAmounts()
    {
        // Arrange
        var config = new LabourWelfareFundConfiguration
        {
            Status = ComponentStatus.Active,
            EmployeeContributionAmount = 20m,
            EmployerContributionAmount = 40m
        };

        // Act
        var result = _sut.CalculateLwf(true, config);

        // Assert
        Assert.Equal(20m, result.EmployeeContribution);
        Assert.Equal(40m, result.EmployerContribution);
    }

    [Fact]
    public void CalculateLwf_InactiveMonth_ReturnsZero()
    {
        // Arrange
        var config = new LabourWelfareFundConfiguration
        {
            Status = ComponentStatus.Active,
            EmployeeContributionAmount = 20m,
            EmployerContributionAmount = 40m
        };

        // Act
        var result = _sut.CalculateLwf(false, config);

        // Assert
        Assert.Equal(0m, result.EmployeeContribution);
        Assert.Equal(0m, result.EmployerContribution);
    }

    [Fact]
    public void CalculateLwf_NullConfig_ReturnsZero()
    {
        // Act
        var result = _sut.CalculateLwf(true, null);

        // Assert
        Assert.Equal(0m, result.EmployeeContribution);
        Assert.Equal(0m, result.EmployerContribution);
    }

    [Fact]
    public void CalculateLwf_InactiveComponent_ReturnsZero()
    {
        // Arrange
        var config = new LabourWelfareFundConfiguration
        {
            Status = ComponentStatus.Inactive,
            EmployeeContributionAmount = 20m,
            EmployerContributionAmount = 40m
        };

        // Act
        var result = _sut.CalculateLwf(true, config);

        // Assert
        Assert.Equal(0m, result.EmployeeContribution);
        Assert.Equal(0m, result.EmployerContribution);
    }

#endregion
}