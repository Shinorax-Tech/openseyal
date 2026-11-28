using Seyal.Domain.Services.Payroll;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services.Payroll;

public class FullAndFinalSettlementServiceTests
{
    private readonly FullAndFinalSettlementService _sut = new();

#region CalculateGratuity Tests

    [Fact]
    public void CalculateGratuity_NotEligible_ShortTenure_ReturnsZero()
    {
        // Arrange
        var joinedAt = new DateOnly(2020, 1, 1);
        var exitDate = new DateOnly(2023, 1, 1); // Exactly 3 years (1096 days)
        var lastDrawnBasic = 10000m;

        // Act
        var result = _sut.CalculateGratuity(joinedAt, exitDate, lastDrawnBasic);

        // Assert
        Assert.False(result.IsEligible);
        Assert.Equal(0, result.YearsOfService);
        Assert.Equal(0m, result.PayoutAmount);
        Assert.Equal(0m, result.ExemptAmount);
        Assert.Equal(0m, result.TaxableAmount);
    }

    [Fact]
    public void CalculateGratuity_BarelyEligible_RoundsUpToFiveYears()
    {
        // Arrange
        var joinedAt = new DateOnly(2020, 1, 1);
        var exitDate = new DateOnly(2024, 8, 28); // 1701 days (>= 1700 threshold). 1701/365.25 = ~4.65 (rounds to 5)
        var lastDrawnBasic = 26000m;

        // Act
        var result = _sut.CalculateGratuity(joinedAt, exitDate, lastDrawnBasic);

        // Assert
        Assert.True(result.IsEligible);
        Assert.Equal(5, result.YearsOfService);
        Assert.Equal(75000m, result.PayoutAmount); // (15/26) * 26000 * 5 = 75000
        Assert.Equal(75000m, result.ExemptAmount); // Completely exempt
        Assert.Equal(0m, result.TaxableAmount);
    }

    [Fact]
    public void CalculateGratuity_ClearlyEligible_RoundsDown()
    {
        // Arrange
        var joinedAt = new DateOnly(2018, 1, 1);
        var exitDate = new DateOnly(2023, 3, 1); // 1885 days. 1885/365.25 = ~5.16 (rounds down to 5)
        var lastDrawnBasic = 52000m;

        // Act
        var result = _sut.CalculateGratuity(joinedAt, exitDate, lastDrawnBasic);

        // Assert
        Assert.True(result.IsEligible);
        Assert.Equal(5, result.YearsOfService);
        Assert.Equal(150000m, result.PayoutAmount); // (15/26) * 52000 * 5 = 150000
        Assert.Equal(150000m, result.ExemptAmount);
        Assert.Equal(0m, result.TaxableAmount);
    }

    [Fact]
    public void CalculateGratuity_ClearlyEligible_RoundsUp()
    {
        // Arrange
        var joinedAt = new DateOnly(2018, 1, 1);
        var exitDate = new DateOnly(2023, 9, 1); // 2069 days. 2069/365.25 = ~5.66 (rounds up to 6)
        var lastDrawnBasic = 52000m;

        // Act
        var result = _sut.CalculateGratuity(joinedAt, exitDate, lastDrawnBasic);

        // Assert
        Assert.True(result.IsEligible);
        Assert.Equal(6, result.YearsOfService);
        Assert.Equal(180000m, result.PayoutAmount); // (15/26) * 52000 * 6 = 180000
    }

    [Fact]
    public void CalculateGratuity_InvalidDates_ExitBeforeJoin_ReturnsZero()
    {
        // Arrange
        var joinedAt = new DateOnly(2023, 1, 1);
        var exitDate = new DateOnly(2022, 1, 1);
        var lastDrawnBasic = 52000m;

        // Act
        var result = _sut.CalculateGratuity(joinedAt, exitDate, lastDrawnBasic);

        // Assert
        Assert.False(result.IsEligible);
        Assert.Equal(0, result.YearsOfService);
        Assert.Equal(0m, result.PayoutAmount);
    }

    [Fact]
    public void CalculateGratuity_Boundary_OneDayShort_ReturnsZero()
    {
        // Arrange
        var joinedAt = new DateOnly(2020, 1, 1);
        var exitDate = joinedAt.AddDays(1699); // Exactly 1 day short of the 1700 day threshold
        var lastDrawnBasic = 30000m;

        // Act
        var result = _sut.CalculateGratuity(joinedAt, exitDate, lastDrawnBasic);

        // Assert
        Assert.False(result.IsEligible);
        Assert.Equal(0, result.YearsOfService);
        Assert.Equal(0m, result.PayoutAmount);
    }

    [Fact]
    public void CalculateGratuity_Boundary_ExactThreshold_RoundsUp()
    {
        // Arrange
        var joinedAt = new DateOnly(2020, 1, 1);
        var exitDate = joinedAt.AddDays(1700); // 1700 / 365.25 = 4.654 (rounds to 5)
        var lastDrawnBasic = 30000m;

        // Act
        var result = _sut.CalculateGratuity(joinedAt, exitDate, lastDrawnBasic);

        // Assert
        Assert.True(result.IsEligible);
        Assert.Equal(5, result.YearsOfService);
        Assert.Equal(86538.46m, result.PayoutAmount); // (15/26) * 30000 * 5 = 86538.46
    }

    [Fact]
    public void CalculateGratuity_BasicIsZero_CalculatesEligibilityButZeroPayout()
    {
        // Arrange
        var joinedAt = new DateOnly(2015, 1, 1);
        var exitDate = new DateOnly(2023, 1, 1); // 8 years
        var lastDrawnBasic = 0m;

        // Act
        var result = _sut.CalculateGratuity(joinedAt, exitDate, lastDrawnBasic);

        // Assert
        Assert.True(result.IsEligible);
        Assert.Equal(8, result.YearsOfService);
        Assert.Equal(0m, result.PayoutAmount);
    }

    [Fact]
    public void CalculateGratuity_LargePayout_AppliesStatutoryTaxLimit()
    {
        // Arrange
        var joinedAt = new DateOnly(2000, 1, 1);
        var exitDate = new DateOnly(2025, 1, 1); // 25 years
        var lastDrawnBasic = 1_500_000m;         // 15L Basic

        // Act
        var result = _sut.CalculateGratuity(joinedAt, exitDate, lastDrawnBasic);

        // Assert
        Assert.True(result.IsEligible);
        Assert.Equal(25, result.YearsOfService);

        // Payout: (15/26) * 15,00,000 * 25 = 2,16,34,615.38
        Assert.Equal(21_634_615.38m, result.PayoutAmount);

        // Exemption Limit: 20L
        Assert.Equal(2_000_000m, result.ExemptAmount);

        // Taxable: 2,16,34,615.38 - 20,00,000 = 1,96,34,615.38
        Assert.Equal(19_634_615.38m, result.TaxableAmount);
    }

#endregion

#region CalculateLeaveEncashment Tests

    [Fact]
    public void CalculateLeaveEncashment_PositiveBalance_CalculatesCorrectly()
    {
        // Arrange
        var lastDrawnBasic = 30000m;
        var activeEarnedLeaveBalance = 15m;

        // Act
        var result = _sut.CalculateLeaveEncashment(lastDrawnBasic, activeEarnedLeaveBalance);

        // Assert
        Assert.Equal(15000m, result.PayoutAmount); // (30000 / 30) * 15 = 15000
        Assert.Equal(15000m, result.ExemptAmount); // Entirely exempt
        Assert.Equal(0m, result.TaxableAmount);
    }

    [Fact]
    public void CalculateLeaveEncashment_FractionalBalance_CalculatesCorrectly()
    {
        // Arrange
        var lastDrawnBasic = 30000m;
        var activeEarnedLeaveBalance = 12.5m;

        // Act
        var result = _sut.CalculateLeaveEncashment(lastDrawnBasic, activeEarnedLeaveBalance);

        // Assert
        Assert.Equal(12500m, result.PayoutAmount); // (30000 / 30) * 12.5 = 12500
    }

    [Fact]
    public void CalculateLeaveEncashment_ZeroOrNegativeBalance_ReturnsZero()
    {
        // Arrange
        var lastDrawnBasic = 30000m;

        // Act
        var resultZero = _sut.CalculateLeaveEncashment(lastDrawnBasic, 0m);
        var resultNegative = _sut.CalculateLeaveEncashment(lastDrawnBasic, -5m);

        // Assert
        Assert.Equal(0m, resultZero.PayoutAmount);
        Assert.Equal(0m, resultNegative.PayoutAmount);
    }

    [Fact]
    public void CalculateLeaveEncashment_ZeroOrNegativeBasic_ReturnsZero()
    {
        // Arrange
        var activeEarnedLeaveBalance = 10m;

        // Act
        var resultZero = _sut.CalculateLeaveEncashment(0m, activeEarnedLeaveBalance);
        var resultNegative = _sut.CalculateLeaveEncashment(-5000m, activeEarnedLeaveBalance);

        // Assert
        Assert.Equal(0m, resultZero.PayoutAmount);
        Assert.Equal(0m, resultNegative.PayoutAmount);
    }

    [Fact]
    public void CalculateLeaveEncashment_MicroFractionalBalance_CalculatesCorrectly()
    {
        // Arrange
        var lastDrawnBasic = 15000m;
        var activeEarnedLeaveBalance = 0.25m; // Quarter day

        // Act
        var result = _sut.CalculateLeaveEncashment(lastDrawnBasic, activeEarnedLeaveBalance);

        // Assert
        Assert.Equal(125m, result.PayoutAmount); // (15000 / 30) * 0.25
    }

    [Fact]
    public void CalculateLeaveEncashment_RepeatingDecimal_RoundsToTwoPlaces()
    {
        // Arrange
        var lastDrawnBasic = 33333m;
        var activeEarnedLeaveBalance = 7m;

        // Act
        var result = _sut.CalculateLeaveEncashment(lastDrawnBasic, activeEarnedLeaveBalance);

        // Assert
        Assert.Equal(7777.70m, result.PayoutAmount); // (33333 / 30) * 7 = 7777.7
    }

    [Fact]
    public void CalculateLeaveEncashment_LargeBalance_SplitsTaxableAndExemptCorrectly()
    {
        // Arrange
        var lastDrawnBasic = 400_000m;       // Extremely high basic
        var activeEarnedLeaveBalance = 300m; // Lots of leaves hoarded

        // Act
        var result = _sut.CalculateLeaveEncashment(lastDrawnBasic, activeEarnedLeaveBalance);

        // Assert
        // Payout = (4,00,000 / 30) * 300 = 40,00,000 (₹40 Lakhs)
        Assert.Equal(4_000_000m, result.PayoutAmount);

        // Exemption Limit hits the 25L statutory cap
        Assert.Equal(2_500_000m, result.ExemptAmount);

        // Taxable amount is the remainder (15L)
        Assert.Equal(1_500_000m, result.TaxableAmount);
    }

#endregion

#region CalculateNoticePayRecovery Tests

    [Fact]
    public void CalculateNoticePayRecovery_ServedLess_CalculatesShortfall()
    {
        // Arrange
        var lastDrawnTotalGross = 90000m;
        var requiredNoticeDays = 30;
        var actualNoticeServedDays = 10;

        // Act
        var result = _sut.CalculateNoticePayRecovery(lastDrawnTotalGross, requiredNoticeDays, actualNoticeServedDays);

        // Assert
        Assert.Equal(60000m, result); // Shortfall 20 days. (90000 / 30) * 20 = 60000
    }

    [Fact]
    public void CalculateNoticePayRecovery_ServedExact_ReturnsZero()
    {
        // Arrange
        var lastDrawnTotalGross = 90000m;
        var requiredNoticeDays = 30;
        var actualNoticeServedDays = 30;

        // Act
        var result = _sut.CalculateNoticePayRecovery(lastDrawnTotalGross, requiredNoticeDays, actualNoticeServedDays);

        // Assert
        Assert.Equal(0m, result);
    }

    [Fact]
    public void CalculateNoticePayRecovery_ServedMore_ReturnsZero()
    {
        // Arrange
        var lastDrawnTotalGross = 90000m;
        var requiredNoticeDays = 30;
        var actualNoticeServedDays = 45;

        // Act
        var result = _sut.CalculateNoticePayRecovery(lastDrawnTotalGross, requiredNoticeDays, actualNoticeServedDays);

        // Assert
        Assert.Equal(0m, result);
    }

#endregion
}