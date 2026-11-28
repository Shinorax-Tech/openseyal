using Seyal.Domain.Entities.Investments;
using Seyal.Domain.Enums;
using Seyal.Domain.Services.Payroll;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services.Payroll;

public class TdsProjectionServiceTests
{
    private readonly TdsProjectionService _sut = new();

    [Fact]
    public void CalculateMonthlyTds_NewRegime_BelowRebateThreshold_PaysZeroTax()
    {
        // Arrange
        // NTI = 12,75,000 - 75,000 (Std Ded) = 12,00,000
        // Slabs: 0-4L (0), 4-8L (20k), 8-12L (40k) = 60k base tax.
        // Full rebate applies because NTI <= 12L.
        var ctx = new TdsCalculationContext(
            TaxRegime.India_New_2026,
            30,
            12_75_000m,
            0m, // Basic
            0m, // HRA
            0m,
            0m,
            1, // Using 1 returns the exact annual tax payable
            [],
            0m);

        // Act
        var result = _sut.CalculateMonthlyTds(ctx);

        // Assert
        Assert.Equal(0m, result);
    }

    [Fact]
    public void CalculateMonthlyTds_NewRegime_MarginalRelief87A_AppliesCorrectly()
    {
        // Arrange
        // NTI = 12,85,000 - 75,000 = 12,10,000 (Exceeds 12L limit by 10k)
        // Base Tax = 61,500. 
        // 87A Marginal Relief restricts tax to the excess income = 10,000.
        // Cess = 400. Total Tax = 10,400.
        var ctx = new TdsCalculationContext(
            TaxRegime.India_New_2026,
            30,
            12_85_000m,
            0m, // Basic
            0m, // HRA
            0m,
            0m,
            1,
            [],
            0m);

        // Act
        var result = _sut.CalculateMonthlyTds(ctx);

        // Assert
        Assert.Equal(10_400m, result);
    }

    [Fact]
    public void CalculateMonthlyTds_OldRegime_MaxesOutChapterViaDeductions()
    {
        // Arrange
        // Gross: 15L. PT: 2.5k.
        // HP Loss declared: 2.5L (Should cap at 2L). Adjusted Gross = 12,97,500
        // Std Ded: 50k.
        // 80C: 1.5L, 80CCD1B: 50k, 80D: 25k (Total deductions: 2.25L).
        // NTI: 12,97,500 - 50,000 - 2,25,000 = 10,22,500.
        // Tax on 10,22,500 = 1,12,500 (up to 10L) + 30% of 22,500 (6,750) = 1,19,250.
        // Cess @ 4% = 4,770. Total = 1,24,020.
        var investments = new List<InvestmentDeclarationItem>
        {
            new()
            {
                SectionCategory = SectionCategory.Section80C, InvestmentType = InvestmentType.Ppf,
                ApprovedAmount = 1_50_000m
            },
            new()
            {
                SectionCategory = SectionCategory.Section80Ccd1b, InvestmentType = InvestmentType.NpsTier1,
                ApprovedAmount = 50_000m
            },
            new()
            {
                SectionCategory = SectionCategory.Section80D, InvestmentType = InvestmentType.MediclaimSelf,
                ApprovedAmount = 25_000m
            },
            new()
            {
                SectionCategory = SectionCategory.Section24b,
                InvestmentType = InvestmentType.HomeLoanInterestSelfOccupied, ApprovedAmount = 2_50_000m
            }
        };

        var ctx = new TdsCalculationContext(
            TaxRegime.India_Old_2026,
            35,
            15_00_000m,
            0m, // Basic
            0m, // HRA
            2_500m,
            0m,
            1,
            investments,
            0m);

        // Act
        var result = _sut.CalculateMonthlyTds(ctx);

        // Assert
        Assert.Equal(1_24_020m, result);
    }

    [Fact]
    public void CalculateMonthlyTds_OldRegime_AppliesSurchargeMarginalRelief()
    {
        // Arrange
        // Gross: 51.5L. Std Ded: 50k. NTI: 51L.
        // Base Tax: 13,42,500. Surcharge (10%): 1,34,250. Total: 14,76,750.
        // Relief Check: Tax on exact 50L (13,12,500) + Excess Income (1L) = 14,12,500.
        // Tax capped at 14,12,500. Cess @ 4% = 56,500. Total = 14,69,000.
        var ctx = new TdsCalculationContext(
            TaxRegime.India_Old_2026,
            40,
            51_50_000m,
            0m, // Basic
            0m, // HRA
            0m,
            0m,
            1,
            [],
            0m);

        // Act
        var result = _sut.CalculateMonthlyTds(ctx);

        // Assert
        Assert.Equal(14_69_000m, result);
    }

    [Fact]
    public void CalculateMonthlyTds_OldRegime_SeniorCitizenExemption()
    {
        // Arrange
        // Age: 65 (3L basic exemption).
        // Gross: 8.5L. Std Ded: 50k. NTI: 8L.
        // Slabs: 0-3L (0), 3-5L (10k), 5-8L (60k). Base Tax: 70k.
        // Cess @ 4%: 2,800. Total = 72,800.
        var ctx = new TdsCalculationContext(
            TaxRegime.India_Old_2026,
            65,
            8_50_000m,
            0m, // Basic
            0m, // HRA
            0m,
            0m,
            1,
            [],
            0m);

        // Act
        var result = _sut.CalculateMonthlyTds(ctx);

        // Assert
        Assert.Equal(72_800m, result);
    }

    [Fact]
    public void CalculateMonthlyTds_OldRegime_Section80Gg_CalculatesAdjustedTotalIncomeCorrectly()
    {
        // Arrange
        // Gross: 7L, Std Ded: 50k. Rent Paid: 1.2L.
        // Correct ATI = 7L - 50k = 6.5L.
        // 80GG Limits: (A) 60k, (B) 25% of 6.5L = 1.625L, (C) Rent - 10% of ATI = 1.2L - 65k = 55k.
        // Allowed 80GG = 55k (Lowest). NTI = 7L - 50k - 55k = 5.95L.
        // Tax on 5.95L = 12,500 + 19,000 (20% of 95k) = 31,500. Cess = 1,260. Total = 32,760.
        var investments = new List<InvestmentDeclarationItem>
        {
            new()
            {
                SectionCategory = SectionCategory.Section80Gg, InvestmentType = InvestmentType.HouseRent80GG,
                ApprovedAmount = 1_20_000m
            }
        };

        var ctx = new TdsCalculationContext(
            TaxRegime.India_Old_2026,
            30,
            7_00_000m,
            0m, // Basic
            0m, // HRA
            0m,
            0m,
            1,
            investments,
            0m);

        // Act
        var result = _sut.CalculateMonthlyTds(ctx);

        // Assert
        Assert.Equal(32_760m, result);
    }

    [Fact]
    public void CalculateMonthlyTds_NewRegime_SurchargeCappedAt25Percent()
    {
        // Arrange
        // Gross: 5.5 Crores. Std Ded: 75k. NTI: 5,49,25,000.
        // Base Tax: 1,60,57,500.
        // Surcharge limit in New Regime is max 25% (Unlike 37% in Old).
        // 25% of 1,60,57,500 = 40,14,375. Total Base + Surcharge = 2,00,71,875.
        // Cess (4%) = 8,02,875. Total = 2,08,74,750.
        var ctx = new TdsCalculationContext(
            TaxRegime.India_New_2026,
            45,
            5_50_00_000m,
            0m, // Basic
            0m, // HRA
            0m,
            0m,
            1,
            [],
            0m);

        // Act
        var result = _sut.CalculateMonthlyTds(ctx);

        // Assert
        Assert.Equal(2_08_74_750m, result);
    }

    [Fact]
    public void CalculateMonthlyTds_OldRegime_SuperSeniorCitizenExemption()
    {
        // Arrange
        // Age: 82 (5L basic exemption).
        // Gross: 12L. Std Ded: 50k. NTI: 11.5L.
        // Slabs: 0-5L (0), 5-10L (1,00,000), 10-11.5L (45,000). Base Tax: 1,45,000.
        // Cess @ 4%: 5,800. Total = 1,50,800.
        var ctx = new TdsCalculationContext(
            TaxRegime.India_Old_2026,
            82,
            12_00_000m,
            0m, // Basic
            0m, // HRA
            0m,
            0m,
            1,
            [],
            0m);

        // Act
        var result = _sut.CalculateMonthlyTds(ctx);

        // Assert
        Assert.Equal(1_50_800m, result);
    }

    [Fact]
    public void CalculateMonthlyTds_OldRegime_Section80U_AppliesFlatDeduction()
    {
        // Arrange
        // Gross: 10L. Std Ded: 50k. 
        // 80U Declared: 1,000. Code should override this with flat 1.25L for severe.
        // NTI: 10L - 50k - 1.25L = 8.25L.
        // Slabs: 0-2.5L (0), 2.5-5L (12,500), 5-8.25L (65,000). Base Tax: 77,500.
        // Cess @ 4%: 3,100. Total = 80,600.
        var investments = new List<InvestmentDeclarationItem>
        {
            new()
            {
                SectionCategory = SectionCategory.Section80U, InvestmentType = InvestmentType.SelfDisabilitySevere,
                ApprovedAmount = 1_000m
            }
        };

        var ctx = new TdsCalculationContext(
            TaxRegime.India_Old_2026,
            30,
            10_00_000m,
            0m, // Basic
            0m, // HRA
            0m,
            0m,
            1,
            investments,
            0m);

        // Act
        var result = _sut.CalculateMonthlyTds(ctx);

        // Assert
        Assert.Equal(80_600m, result);
    }

    [Fact]
    public void CalculateMonthlyTds_OldRegime_Section80D_CorrectlyCapsSubLimits()
    {
        // Arrange
        // Gross: 10L. Std Ded: 50k. 
        // 80D Investments:
        // Self Premium: 15k, Self Prev: 4k (Total 19k, under 25k cap).
        // Prev Health remaining budget: 5k max overall - 4k used = 1k remaining.
        // Parent (>60) Premium: 48k. Parent Prev: 3k (but capped at 1k).
        // Total Parent: 48k + 1k = 49k (under 50k senior cap).
        // Total 80D allowed: 19k + 49k = 68k.
        // NTI: 10L - 50k - 68k = 8.82L.
        // Tax: 12,500 + 76,400 = 88,900. Cess = 3,556. Total = 92,456.
        var investments = new List<InvestmentDeclarationItem>
        {
            new()
            {
                SectionCategory = SectionCategory.Section80D, InvestmentType = InvestmentType.MediclaimSelf,
                ApprovedAmount = 15_000m
            },
            new()
            {
                SectionCategory = SectionCategory.Section80D, InvestmentType = InvestmentType.PreventiveHealthCheckup,
                ApprovedAmount = 4_000m
            },
            new()
            {
                SectionCategory = SectionCategory.Section80D,
                InvestmentType = InvestmentType.MediclaimSelfParentsSenior, ApprovedAmount = 48_000m
            },
            new()
            {
                SectionCategory = SectionCategory.Section80D,
                InvestmentType = InvestmentType.PreventiveHealthCheckupParents, ApprovedAmount = 3_000m
            }
        };

        var ctx = new TdsCalculationContext(
            TaxRegime.India_Old_2026,
            30,
            10_00_000m,
            0m, // Basic
            0m, // HRA
            0m,
            0m,
            1,
            investments,
            0m);

        // Act
        var result = _sut.CalculateMonthlyTds(ctx);

        // Assert
        Assert.Equal(92_456m, result);
    }

    [Fact]
    public void CalculateMonthlyTds_NewRegime_Section80Cch_IsAllowed()
    {
        // Arrange
        // Gross: 15L (to bypass 87A rebate limit of 12L). Std Ded: 75k. 
        // 80CCH Agniveer Corpus Fund: 50k (Allowed in New Regime).
        // NTI: 15L - 75k - 50k = 13.75L.
        // Slabs: 0-4L (0), 4-8L (20k), 8-12L (40k), 12-13.75L (26.25k). Base Tax: 86,250.
        // No 87A Rebate. Cess @ 4%: 3,450. Total = 89,700.
        var investments = new List<InvestmentDeclarationItem>
        {
            new()
            {
                SectionCategory = SectionCategory.Section80Cch, InvestmentType = InvestmentType.AgniveerCorpusFund,
                ApprovedAmount = 50_000m
            }
        };

        var ctx = new TdsCalculationContext(
            TaxRegime.India_New_2026,
            25,
            15_00_000m,
            0m, // Basic
            0m, // HRA
            0m,
            0m,
            1,
            investments,
            0m);

        // Act
        var result = _sut.CalculateMonthlyTds(ctx);

        // Assert
        Assert.Equal(89_700m, result);
    }

    [Fact]
    public void CalculateMonthlyTds_NewRegime_HousePropertyLoss_IsIgnored()
    {
        // Arrange
        // Gross: 15L (to bypass 87A rebate limit of 12L). Std Ded: 75k.
        // Declared Let Out Interest Loss: 1.5L. (Ignored in New Regime).
        // NTI: 15L - 75k = 14.25L.
        // Slabs: 0-4L (0), 4-8L (20k), 8-12L (40k), 12-14.25L (33.75k). Base Tax: 93,750.
        // No 87A Rebate. Cess @ 4%: 3,750. Total = 97,500.
        var investments = new List<InvestmentDeclarationItem>
        {
            new()
            {
                SectionCategory = SectionCategory.Section24b, InvestmentType = InvestmentType.HomeLoanInterestLetOut,
                ApprovedAmount = 1_50_000m
            }
        };

        var ctx = new TdsCalculationContext(
            TaxRegime.India_New_2026,
            35,
            15_00_000m,
            0m, // Basic
            0m, // HRA
            0m,
            0m,
            1,
            investments,
            0m);

        // Act
        var result = _sut.CalculateMonthlyTds(ctx);

        // Assert
        Assert.Equal(97_500m, result);
    }

    [Fact]
    public void CalculateMonthlyTds_NewRegime_RebateMarginalRelief_AppliesCorrectly()
    {
        // Arrange
        // Income Tax Act Sec 87A Proviso (b): Marginal relief applies in New Regime for income just over 12L.
        // Gross: 12,85,000. Std Ded: 75,000. NTI: 12,10,000 (Exceeds limit by 10k).
        // Base Tax: 0-4L(0), 4-8L(20k), 8-12L(40k), 12-12.1L(1.5k) = 61,500.
        // Marginal relief caps the tax to the excess income over 12L = 10,000.
        var ctx = new TdsCalculationContext(
            TaxRegime.India_New_2026,
            30,
            12_85_000m,
            0m, // Basic
            0m, // HRA
            0m,
            0m,
            1,
            [],
            0m);

        // Act
        var result = _sut.CalculateMonthlyTds(ctx);

        // Assert
        Assert.Equal(10_400m, result);
    }

    [Fact]
    public void CalculateMonthlyTds_OldRegime_SeniorCitizen_SlabsAndNoRebate()
    {
        // Arrange
        // Old Regime Senior Citizen (60-79 years). Exemption up to 3L.
        // Gross: 8,50,000. Std Ded: 50,000. NTI: 8,00,000.
        // Slabs: 0-3L(0), 3-5L(5% = 10k), 5-8L(20% = 60k). Base Tax = 70,000.
        // Rebate = 0 (Income > 5L).
        // Cess @ 4% = 2,800. Total = 72,800.
        var ctx = new TdsCalculationContext(
            TaxRegime.India_Old_2026,
            65,
            8_50_000m,
            0m, // Basic
            0m, // HRA
            0m,
            0m,
            1,
            [],
            0m);

        // Act
        var result = _sut.CalculateMonthlyTds(ctx);

        // Assert
        Assert.Equal(72_800m, result);
    }

    [Fact]
    public void CalculateMonthlyTds_NewRegime_SurchargeMarginalRelief_At50LakhBoundary()
    {
        // Arrange
        // Marginal relief from surcharge if income exceeds 50 Lakhs.
        // Gross: 51,25,000. Std Ded: 75,000. NTI: 50,50,000.
        // Base Tax: 0-24L(3L), 24L-50.5L(30% = 7.95L). Base Tax = 10,95,000.
        // Surcharge @ 10% = 1,09,500. Total (Normal) = 12,04,500.
        // Relief Check: Tax on exact 50L = 10,80,000 (Surcharge = 0).
        // Max Payable = 10,80,000 + 50,000 (Excess Income) = 11,30,000.
        // 12,04,500 > 11,30,000, so tax is capped at 11,30,000.
        // Cess @ 4% = 45,200. Total = 11,75,200.
        var ctx = new TdsCalculationContext(
            TaxRegime.India_New_2026,
            35,
            51_25_000m,
            0m, // Basic
            0m, // HRA
            0m,
            0m,
            1,
            [],
            0m);

        // Act
        var result = _sut.CalculateMonthlyTds(ctx);

        // Assert
        Assert.Equal(11_75_200m, result);
    }

    [Fact]
    public void CalculateMonthlyTds_OldRegime_SurchargeExceeds5Crore_Applies37Percent()
    {
        // Arrange
        // Old Regime Surcharge > 5 Crores is 37%. (New regime is capped at 25%).
        // Gross: 6,00,50,000. Std Ded: 50,000. NTI: 6,00,00,000 (6 Crores).
        // Base Tax: 0-10L(1.125L), 10L-6Cr(30% = 1.77Cr). Base Tax = 1,78,12,500.
        // Surcharge @ 37% = 65,90,625. Total = 2,44,03,125.
        // Cess @ 4% = 9,76,125. Total = 2,53,79,250.
        var ctx = new TdsCalculationContext(
            TaxRegime.India_Old_2026,
            40,
            6_00_50_000m,
            0m, // Basic
            0m, // HRA
            0m,
            0m,
            1,
            [],
            0m);

        // Act
        var result = _sut.CalculateMonthlyTds(ctx);

        // Assert
        Assert.Equal(2_53_79_250m, result);
    }

    [Fact]
    public void CalculateMonthlyTds_OldRegime_Section80EEA_Requires24bExhaustion()
    {
        // Arrange
        // "deduction u/s 80EEA can be claimed only if the limit in section 24(b) is exhausted."
        // Section 24(b) limit is 2,00,000.
        // If 24(b) declared is 1,00,000, it is NOT exhausted, so 80EEA should be completely ignored/rejected.
        // Gross: 10,50,000. Std Ded: 50,000.
        // 24(b) claimed: 1,00,000.
        // 80EEA claimed: 1,50,000 (Should be ignored).
        // NTI: 10.5L - 50k(Std) - 1L(24b) = 9,00,000.
        // Tax on 9L: 0-2.5L(0), 2.5-5L(12.5k), 5-9L(80k). Base Tax = 92,500.
        // Cess @ 4% = 3,700. Total = 96,200.
        var investments = new List<InvestmentDeclarationItem>
        {
            new()
            {
                SectionCategory = SectionCategory.Section24b,
                InvestmentType = InvestmentType.HomeLoanInterestSelfOccupied,
                ApprovedAmount = 1_00_000m
            },
            new()
            {
                SectionCategory = SectionCategory.Section80E_EE_EEA_EEB,
                InvestmentType = InvestmentType.AffordableHousingLoanInterest, // 80EEA
                ApprovedAmount = 1_50_000m
            }
        };

        var ctx = new TdsCalculationContext(
            TaxRegime.India_Old_2026,
            30,
            10_50_000m,
            0m, // Basic
            0m, // HRA
            0m,
            0m,
            1,
            investments,
            0m);

        // Act
        var result = _sut.CalculateMonthlyTds(ctx);

        // Assert
        Assert.Equal(96_200m, result);
    }

    [Fact]
    public void CalculateMonthlyTds_Gross960000_NewRegime_ReturnsZeroDueToRebate()
    {
        // Arrange
        // Gross: 9,60,000. Std Ded: 75,000. NTI: 8,85,000.
        // Base Tax: 0-4L(0), 4-8L(20k), 8-8.85L(8.5k) = 28,500.
        // Rebate u/s 87A applies fully because NTI <= 12,00,000 limit.
        // Total Tax = 0.
        var ctx = new TdsCalculationContext(
            TaxRegime.India_New_2026,
            30,
            9_60_000m,
            0m, // Basic
            0m, // HRA
            0m,
            0m,
            1, // Using 1 returns the exact total annual tax payable
            [],
            0m);

        // Act
        var result = _sut.CalculateMonthlyTds(ctx);

        // Assert
        Assert.Equal(0m, result);
    }

    [Fact]
    public void CalculateMonthlyTds_Gross960000_OldRegime_CalculatesWithSlabsAndCess()
    {
        // Arrange
        // Gross: 9,60,000. Std Ded: 50,000. NTI: 9,10,000.
        // Base Tax: 0-2.5L(0), 2.5-5L(12.5k), 5-9.1L(20% of 4.1L = 82k) = 94,500.
        // Rebate u/s 87A NOT applicable because NTI > 5,00,000.
        // Cess @ 4% = 3,780. Total Tax = 98,280.
        var ctx = new TdsCalculationContext(
            TaxRegime.India_Old_2026,
            30,
            9_60_000m,
            0m, // Basic
            0m, // HRA
            0m,
            0m,
            1,
            [],
            0m);

        // Act
        var result = _sut.CalculateMonthlyTds(ctx);

        // Assert
        Assert.Equal(98_280m, result);
    }

#region New HRA & 80CCD(2) Exemption Tests

    [Fact]
    public void CalculateMonthlyTds_OldRegime_HraExemption_AppliesCorrectLimit()
    {
        // Arrange
        // Gross: 10L. Basic: 5L. HRA received: 2.5L. Rent paid: 2L.
        // Exemption rule: Min(2.5L, 2L - 10% of 5L (50k) = 1.5L, 50% of 5L = 2.5L) -> Exemption = 1.5L.
        // Taxable = 10L - 1.5L(HRA) - 50k(StdDed) = 8L.
        // Tax on 8L (Old Regime): 0-2.5L(0), 2.5-5L(12.5k), 5-8L(60k) = 72.5k. Cess = 2.9k. Total = 75,400.
        var investments = new List<InvestmentDeclarationItem>
        {
            new()
            {
                SectionCategory = SectionCategory.Section80Gg, // Reused logically if mapping lacks 10(13A)
                InvestmentType = InvestmentType.RentReceiptsForHra,
                ApprovedAmount = 2_00_000m // Rent Paid
            }
        };

        var ctx = new TdsCalculationContext(
            TaxRegime.India_Old_2026,
            30,
            10_00_000m,
            5_00_000m, // Basic
            2_50_000m, // HRA
            0m,
            0m,
            1,
            investments,
            0m);

        // Act
        var result = _sut.CalculateMonthlyTds(ctx);

        // Assert
        Assert.Equal(75_400m, result);
    }

    [Fact]
    public void CalculateMonthlyTds_OldRegime_80CCD2_CapsAt10PercentBasic()
    {
        // Arrange
        // Gross: 10L. Basic: 4L.
        // Employer NPS = 60k (15% of basic).
        // Should cap at 10% = 40k.
        // NTI = 10L - 50k(Std) - 40k(80CCD2) = 9.1L.
        // Tax on 9.1L: 12.5k + 82k = 94.5k + 4% cess = 98,280.
        var ctx = new TdsCalculationContext(
            TaxRegime.India_Old_2026,
            30,
            10_00_000m,
            4_00_000m, // Basic
            0m,        // HRA
            0m,
            0m,
            1,
            [],
            60_000m // Employer NPS > 10%
        );

        // Act
        var result = _sut.CalculateMonthlyTds(ctx);

        // Assert
        Assert.Equal(98_280m, result);
    }

    [Fact]
    public void CalculateMonthlyTds_NewRegime_80CCD2_CapsAt14PercentBasic()
    {
        // Arrange
        // Gross: 15L. Basic: 5L.
        // Employer NPS = 1L (20% of basic).
        // Should cap at 14% = 70k.
        // NTI = 15L - 75k(Std) - 70k(80CCD2) = 13.55L.
        // Tax on 13.55L: 4L(0) + 4L(20k) + 4L(40k) + 1.55L(23.25k) = 83,250 + 4% cess = 86,580.
        var ctx = new TdsCalculationContext(
            TaxRegime.India_New_2026,
            30,
            15_00_000m,
            5_00_000m, // Basic
            0m,        // HRA
            0m,
            0m,
            1,
            [],
            1_00_000m // Employer NPS > 14%
        );

        // Act
        var result = _sut.CalculateMonthlyTds(ctx);

        // Assert
        Assert.Equal(86_580m, result);
    }

#endregion
}