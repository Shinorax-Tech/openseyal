using Seyal.Domain.Common;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services;

public class LeaveCalculationEngineTests
{
    private readonly LeaveCalculationEngine _sut = new();

    private static WorkWeekProfile StandardProfile
        => new()
        {
            Monday = [1, 2, 3, 4, 5],
            Tuesday = [1, 2, 3, 4, 5],
            Wednesday = [1, 2, 3, 4, 5],
            Thursday = [1, 2, 3, 4, 5],
            Friday = [1, 2, 3, 4, 5],
            Saturday = [], // Off
            Sunday = []    // Off
        };

#region 4. Mandatory Public Holidays

    [Fact]
    public void CalculateLeaveCost_SpanningMandatoryHoliday_SkipsHoliday()
    {
        // Arrange
        var startDate = new DateOnly(2023, 8, 14); // Monday
        var endDate = new DateOnly(2023, 8, 16);   // Wednesday
        var holidays = new List<PublicHoliday>
        {
            new() { Date = new(2023, 8, 15), Name = "Independence Day", Type = PublicHolidayType.Mandatory }
        };

        // Act
        var result = _sut.CalculateLeaveCost(startDate, endDate, LeaveType.Earned, false, StandardProfile, holidays);

        // Assert
        Assert.Equal(2.0m, result.TotalDeductibleDays); // Charges 14th and 16th
        Assert.Single(result.AppliedHolidays);
        Assert.Contains("Independence Day", result.AppliedHolidays);
    }

#endregion

#region 6. Edge Cases

    [Fact]
    public void CalculateLeaveCost_HolidayOverlapsRestDay_PrioritizesHoliday()
    {
        // Arrange
        var date = new DateOnly(2023, 10, 1); // Sunday (Rest day in Standard Profile)
        var holidays = new List<PublicHoliday>
        {
            new() { Date = date, Name = "Gandhi Jayanti (Observed)", Type = PublicHolidayType.Mandatory }
        };

        // Act
        var result = _sut.CalculateLeaveCost(date, date, LeaveType.Earned, false, StandardProfile, holidays);

        // Assert
        Assert.Equal(0m, result.TotalDeductibleDays);
        Assert.Single(result.AppliedHolidays);
        Assert.Equal(0, result.RestDaysSkipped); // The holiday intercepted the check before the rest day logic
        var day = Assert.Single(result.Days);
        Assert.Equal(date, day.Date);
        Assert.Equal(0m, day.Cost);
        Assert.Equal("Holiday: Gandhi Jayanti (Observed)", day.Reason);
    }

#endregion

#region 1. Validation Constraints

    [Fact]
    public void CalculateLeaveCost_EndDateBeforeStartDate_ThrowsArgumentException()
    {
        // Arrange
        var startDate = new DateOnly(2023, 10, 5);
        var endDate = new DateOnly(2023, 10, 1);

        // Act & Assert
        var ex = Assert.Throws<ArgumentException>(() =>
            _sut.CalculateLeaveCost(startDate, endDate, LeaveType.Earned, false, StandardProfile, []));

        Assert.Contains("EndDate cannot be earlier than StartDate", ex.Message);
    }

    [Fact]
    public void CalculateLeaveCost_HalfDayAcrossMultipleDays_ThrowsArgumentException()
    {
        // Arrange
        var startDate = new DateOnly(2023, 10, 1);
        var endDate = new DateOnly(2023, 10, 2);

        // Act & Assert
        var ex = Assert.Throws<ArgumentException>(() =>
            _sut.CalculateLeaveCost(startDate, endDate, LeaveType.Earned, true, StandardProfile, []));

        Assert.Contains("Half-day leaves can only be requested for a single date", ex.Message);
    }

#endregion

#region 2. Basic Deductions

    [Fact]
    public void CalculateLeaveCost_SingleFullDay_DeductsOneDay()
    {
        // Arrange
        var date = new DateOnly(2023, 10, 4); // Wednesday

        // Act
        var result = _sut.CalculateLeaveCost(date, date, LeaveType.Earned, false, StandardProfile, []);

        // Assert
        Assert.Equal(1.0m, result.TotalDeductibleDays);
        Assert.Equal(0, result.RestDaysSkipped);
        Assert.Empty(result.AppliedHolidays);
    }

    [Fact]
    public void CalculateLeaveCost_SingleHalfDay_DeductsHalfDay()
    {
        // Arrange
        var date = new DateOnly(2023, 10, 4); // Wednesday

        // Act
        var result = _sut.CalculateLeaveCost(date, date, LeaveType.Earned, true, StandardProfile, []);

        // Assert
        Assert.Equal(0.5m, result.TotalDeductibleDays);
    }

#endregion

#region 3. Weekends and Rest Days

    [Fact]
    public void CalculateLeaveCost_SpanningStandardWeekend_SkipsSaturdayAndSunday()
    {
        // Arrange
        var startDate = new DateOnly(2023, 10, 6); // Friday
        var endDate = new DateOnly(2023, 10, 9);   // Monday (Total 4 calendar days)

        // Act
        var result = _sut.CalculateLeaveCost(startDate, endDate, LeaveType.Earned, false, StandardProfile, []);

        // Assert
        // Should only charge for Friday and Monday
        Assert.Equal(2.0m, result.TotalDeductibleDays);
        Assert.Equal(2, result.RestDaysSkipped);
    }

    [Fact]
    public void CalculateLeaveCost_ComplexWorkWeek_AlternateSaturdays()
    {
        // Arrange
        var profile = new WorkWeekProfile
        {
            Monday = [1, 2, 3, 4, 5],
            Tuesday = [1, 2, 3, 4, 5],
            Wednesday = [1, 2, 3, 4, 5],
            Thursday = [1, 2, 3, 4, 5],
            Friday = [1, 2, 3, 4, 5],
            Saturday = [1, 3, 5], // 1st, 3rd, 5th Saturday Working
            Sunday = []
        };

        // Oct 9, 2023 is Monday. Oct 14, 2023 is the 2nd Saturday. Oct 15 is Sunday.
        var startDate = new DateOnly(2023, 10, 9);
        var endDate = new DateOnly(2023, 10, 16); // 8 Calendar days

        // Act
        var result = _sut.CalculateLeaveCost(startDate, endDate, LeaveType.Earned, false, profile, []);

        // Assert
        // Days: 9(W), 10(W), 11(W), 12(W), 13(W), 14(Rest), 15(Rest), 16(W) -> 6 deducted, 2 skipped
        Assert.Equal(6.0m, result.TotalDeductibleDays);
        Assert.Equal(2, result.RestDaysSkipped);
    }

#endregion

#region 5. Optional Holidays

    [Fact]
    public void CalculateLeaveCost_ValidOptionalHolidayRequest_DeductsBalance()
    {
        // Arrange
        var date = new DateOnly(2023, 9, 19);
        var holidays = new List<PublicHoliday>
        {
            new() { Date = date, Name = "Ganesh Chaturthi", Type = PublicHolidayType.Optional }
        };

        // Act
        // The employee specifically requests LeaveType = OptionalHoliday
        var result = _sut.CalculateLeaveCost(date, date, LeaveType.OptionalHoliday, false, StandardProfile, holidays);

        // Assert
        // Optional holidays consume the employee's Optional Holiday balance
        Assert.Equal(1.0m, result.TotalDeductibleDays);
    }

    [Fact]
    public void CalculateLeaveCost_InvalidOptionalHolidayRequest_ThrowsApiException()
    {
        // Arrange
        var date = new DateOnly(2023, 9, 20); // No holiday configured on this date
        var holidays = new List<PublicHoliday>();

        // Act & Assert
        var ex = Assert.Throws<ApiException>(() =>
            _sut.CalculateLeaveCost(date, date, LeaveType.OptionalHoliday, false, StandardProfile, holidays));

        Assert.Equal(400, ex.StatusCode);
        Assert.Contains("because no Optional Public Holiday is defined for this date", ex.Message);
    }

    [Fact]
    public void CalculateLeaveCost_StandardLeaveSpanningOptionalHoliday_TreatsAsNormalWorkingDay()
    {
        // Arrange
        var startDate = new DateOnly(2023, 9, 18);
        var endDate = new DateOnly(2023, 9, 20); // 3 calendar days
        var holidays = new List<PublicHoliday>
        {
            new() { Date = new(2023, 9, 19), Name = "Ganesh Chaturthi", Type = PublicHolidayType.Optional }
        };

        // Act
        // Employee requested standard Earned leave, NOT OptionalHoliday
        var result = _sut.CalculateLeaveCost(startDate, endDate, LeaveType.Earned, false, StandardProfile, holidays);

        // Assert
        // The Optional Holiday is ignored, full 3 days are deducted
        Assert.Equal(3.0m, result.TotalDeductibleDays);
        Assert.Empty(result.AppliedHolidays);
        Assert.Equal(new[] { startDate, startDate.AddDays(1), endDate }, result.Days.Select(d => d.Date));
        Assert.All(
            result.Days,
            day =>
            {
                Assert.Equal(1m, day.Cost);
                Assert.Equal("WorkingDay", day.Reason);
            });
    }

#endregion
}