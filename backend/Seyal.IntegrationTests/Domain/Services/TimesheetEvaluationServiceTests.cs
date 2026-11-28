using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services;

public class TimesheetEvaluationServiceTests
{
    private readonly TimesheetEvaluationService _sut = new();

    private static WorkWeekProfile StandardProfile
        => new()
        {
            Monday = [1, 2, 3, 4, 5],
            Tuesday = [1, 2, 3, 4, 5],
            Wednesday = [1, 2, 3, 4, 5],
            Thursday = [1, 2, 3, 4, 5],
            Friday = [1, 2, 3, 4, 5],
            Saturday = [], // Completely Off
            Sunday = []    // Completely Off
        };

    private static WorkWeekProfile AlternateSaturdayProfile
        => new()
        {
            Monday = [1, 2, 3, 4, 5],
            Tuesday = [1, 2, 3, 4, 5],
            Wednesday = [1, 2, 3, 4, 5],
            Thursday = [1, 2, 3, 4, 5],
            Friday = [1, 2, 3, 4, 5],
            Saturday = [1, 3, 5], // 1st, 3rd, 5th are working. 2nd and 4th are Rest Days.
            Sunday = []
        };

    private static Shift StandardShift
        => new()
        {
            StartTime = new(9, 0),
            EndTime = new(17, 0),
            GracePeriodMinutes = 15
        };

    [Fact]
    public void ApprovedWfh_OverridesLateAndRequiresPresence()
    {
        var date = new DateOnly(2026, 10, 8);
        _sut.EvaluateDailyStatus(date, 0, new TimeOnly(11, 0), StandardProfile, [], StandardShift, true)
            .ShouldBe(AttendanceStatus.WorkFromHome);
        _sut.EvaluateDailyStatus(date, 0, null, StandardProfile, [], StandardShift, true)
            .ShouldBe(AttendanceStatus.Absent);
    }

    [Fact]
    public void ApprovedWfh_NoShowPreservesHolidayAndRestDayPrecedence()
    {
        var holiday = new DateOnly(2026, 10, 8);
        var mandatoryHoliday = new[] { new PublicHoliday { Date = holiday, Type = PublicHolidayType.Mandatory } };

        _sut.EvaluateDailyStatus(holiday, 0, null, StandardProfile, mandatoryHoliday, StandardShift, true)
            .ShouldBe(AttendanceStatus.Holiday);
        _sut.EvaluateDailyStatus(new(2026, 10, 11), 0, null, StandardProfile, [], StandardShift, true)
            .ShouldBe(AttendanceStatus.RestDay);
    }

    [Fact]
    public void ApprovedWfh_PunchOnHolidayIsWorkFromHome()
    {
        var holiday = new DateOnly(2026, 10, 8);
        var mandatoryHoliday = new[] { new PublicHoliday { Date = holiday, Type = PublicHolidayType.Mandatory } };

        _sut.EvaluateDailyStatus(
                holiday,
                30,
                new TimeOnly(9, 0),
                StandardProfile,
                mandatoryHoliday,
                StandardShift,
                true)
            .ShouldBe(AttendanceStatus.WorkFromHome);
    }

#region 1. Regular Working Days & Absences

    [Fact]
    public void EvaluateDailyStatus_PerfectAttendance_ReturnsPresent()
    {
        // Arrange
        var date = new DateOnly(2023, 10, 4); // Wednesday
        var clockIn = new TimeOnly(8, 50);    // Before 9:00 AM

        // Act
        var result = _sut.EvaluateDailyStatus(date, 480, clockIn, StandardProfile, [], StandardShift);

        // Assert
        Assert.Equal(AttendanceStatus.Present, result);
    }

    [Fact]
    public void EvaluateDailyStatus_CompleteAbsence_ReturnsAbsent()
    {
        // Arrange
        var date = new DateOnly(2023, 10, 5); // Thursday

        // Act
        var result = _sut.EvaluateDailyStatus(date, 0, null, StandardProfile, [], StandardShift);

        // Assert
        Assert.Equal(AttendanceStatus.Absent, result);
    }

#endregion

#region 2. Shift & Late Tracking

    [Fact]
    public void EvaluateDailyStatus_ClockInWithinGracePeriod_ReturnsPresent()
    {
        // Arrange
        var date = new DateOnly(2023, 10, 6); // Friday
        var clockIn = new TimeOnly(9, 10);    // Shift is 9:00 with 15m grace

        // Act
        var result = _sut.EvaluateDailyStatus(date, 480, clockIn, StandardProfile, [], StandardShift);

        // Assert
        Assert.Equal(AttendanceStatus.Present, result);
    }

    [Fact]
    public void EvaluateDailyStatus_ClockInAfterGracePeriod_ReturnsLate()
    {
        // Arrange
        var date = new DateOnly(2023, 10, 9); // Monday
        var clockIn = new TimeOnly(9, 20);    // Shift is 9:00 with 15m grace (Missed by 5m)

        // Act
        var result = _sut.EvaluateDailyStatus(date, 480, clockIn, StandardProfile, [], StandardShift);

        // Assert
        Assert.Equal(AttendanceStatus.Late, result);
    }

#endregion

#region 3. Public Holidays

    [Fact]
    public void EvaluateDailyStatus_MandatoryHolidayNoWork_ReturnsHoliday()
    {
        // Arrange
        var date = new DateOnly(2023, 8, 15); // Tuesday
        var holidays = new List<PublicHoliday>
        {
            new() { Date = date, Type = PublicHolidayType.Mandatory }
        };

        // Act
        var result = _sut.EvaluateDailyStatus(date, 0, null, StandardProfile, holidays, StandardShift);

        // Assert
        Assert.Equal(AttendanceStatus.Holiday, result);
    }

    [Fact]
    public void EvaluateDailyStatus_MandatoryHolidayWorked_ReturnsPresent()
    {
        // Arrange
        var date = new DateOnly(2023, 8, 15); // Tuesday
        var clockIn = new TimeOnly(10, 0);    // Late clock-in, but shouldn't matter on a holiday override
        var holidays = new List<PublicHoliday>
        {
            new() { Date = date, Type = PublicHolidayType.Mandatory }
        };

        // Act
        var result = _sut.EvaluateDailyStatus(date, 240, clockIn, StandardProfile, holidays, StandardShift);

        // Assert
        Assert.Equal(AttendanceStatus.Present, result); // Showing up overrides holiday/late status
    }

#endregion

#region 4. Weekends & Rest Days (Work Week Profiles)

    [Fact]
    public void EvaluateDailyStatus_StandardWeekendNoWork_ReturnsRestDay()
    {
        // Arrange
        var date = new DateOnly(2023, 10, 15); // Sunday

        // Act
        var result = _sut.EvaluateDailyStatus(date, 0, null, StandardProfile, [], StandardShift);

        // Assert
        Assert.Equal(AttendanceStatus.RestDay, result);
    }

    [Fact]
    public void EvaluateDailyStatus_StandardWeekendWorked_ReturnsPresent()
    {
        // Arrange
        var date = new DateOnly(2023, 10, 15); // Sunday
        var clockIn = new TimeOnly(11, 0);     // Very late, but it's a weekend

        // Act
        var result = _sut.EvaluateDailyStatus(date, 300, clockIn, StandardProfile, [], StandardShift);

        // Assert
        Assert.Equal(AttendanceStatus.Present, result); // Showing up on off-day overrides rest/late
    }

    [Fact]
    public void EvaluateDailyStatus_AlternatingSaturdays_1stSaturdayNoWork_ReturnsAbsent()
    {
        // Arrange
        var date = new DateOnly(2023, 10, 7); // 1st Saturday of Oct 2023

        // Act
        var result = _sut.EvaluateDailyStatus(date, 0, null, AlternateSaturdayProfile, [], StandardShift);

        // Assert
        Assert.Equal(AttendanceStatus.Absent, result); // It's a working day in this profile, so they are absent
    }

    [Fact]
    public void EvaluateDailyStatus_AlternatingSaturdays_2ndSaturdayNoWork_ReturnsRestDay()
    {
        // Arrange
        var date = new DateOnly(2023, 10, 14); // 2nd Saturday of Oct 2023

        // Act
        var result = _sut.EvaluateDailyStatus(date, 0, null, AlternateSaturdayProfile, [], StandardShift);

        // Assert
        Assert.Equal(AttendanceStatus.RestDay, result); // 2nd Saturday is off in this profile
    }

#endregion
}