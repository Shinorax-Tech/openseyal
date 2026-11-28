using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services;

public class OvertimeCalculationServiceTests
{
    private readonly OvertimeCalculationService _sut = new();

    private OvertimeCalculationContext CreateBaseContext()
        => new()
        {
            OrganizationId = Guid.NewGuid(),
            EmployeeId = Guid.NewGuid(),
            PeriodStart = new(2023, 10, 1),
            PeriodEnd = new(2023, 10, 31),
            HourlyRate = 200m,
            OvertimeEarningComponentId = Guid.NewGuid(),
            AttendancePolicy = new() { FullDayHours = 8m },
            OvertimePolicy = new()
            {
                IsEnabled = true,
                CompensationType = OvertimeCompensationType.Monetary,
                PayoutMultiplier = 1.0m,
                MinimumMinutesToQualify = 30,
                MaxOvertimeHoursPerMonth = 40m
            },
            TimeSheets = []
        };

#region 1. Policy & Status Constraints

    [Fact]
    public void CalculateOvertime_PolicyDisabled_ReturnsZero()
    {
        // Arrange
        var context = CreateBaseContext();
        context.OvertimePolicy.IsEnabled = false;
        context.TimeSheets.Add(new() { Status = AttendanceStatus.Present, HoursObserved = 12m }); // 4 hrs OT

        // Act
        var result = _sut.CalculateOvertime(context);

        // Assert
        Assert.Equal(0m, result.TotalApprovedOvertimeHours);
        Assert.Null(result.MonetaryAdjustment);
        Assert.Null(result.ToilTransaction);
    }

    [Fact]
    public void CalculateOvertime_TimesheetNotPresent_IgnoresHours()
    {
        // Arrange
        var context = CreateBaseContext();

        // Employee worked 10 hours on a Holiday, but status isn't 'Present'
        context.TimeSheets.Add(new() { Status = AttendanceStatus.Holiday, HoursObserved = 10m });

        // Act
        var result = _sut.CalculateOvertime(context);

        // Assert
        Assert.Equal(0m, result.TotalApprovedOvertimeHours);
    }

    [Fact]
    public void CalculateOvertime_WorkFromHomeWithObservedHours_Qualifies()
    {
        var context = CreateBaseContext();
        context.TimeSheets.Add(new() { Status = AttendanceStatus.WorkFromHome, HoursObserved = 10m });

        var result = _sut.CalculateOvertime(context);

        Assert.Equal(2m, result.TotalApprovedOvertimeHours);
    }

#endregion

#region 2. Overtime Qualification & Caps

    [Fact]
    public void CalculateOvertime_BelowMinQualifyingMinutes_IgnoresMicroClaims()
    {
        // Arrange
        var context = CreateBaseContext();

        // Expected = 8. Observed = 8.25 (15 mins OT). Min required = 30 mins.
        context.TimeSheets.Add(new() { Status = AttendanceStatus.Present, HoursObserved = 8.25m });

        // Act
        var result = _sut.CalculateOvertime(context);

        // Assert
        Assert.Equal(0m, result.TotalApprovedOvertimeHours);
    }

    [Fact]
    public void CalculateOvertime_ExactlyMeetsMinQualifyingMinutes_ApprovesOvertime()
    {
        // Arrange
        var context = CreateBaseContext();

        // Expected = 8. Observed = 8.5 (30 mins OT). Min required = 30 mins.
        context.TimeSheets.Add(new() { Status = AttendanceStatus.Present, HoursObserved = 8.5m });

        // Act
        var result = _sut.CalculateOvertime(context);

        // Assert
        Assert.Equal(0.5m, result.TotalApprovedOvertimeHours);
    }

    [Fact]
    public void CalculateOvertime_MultipleValidDays_SumsCorrectlyAndFiltersInvalid()
    {
        // Arrange
        var context = CreateBaseContext();
        context.TimeSheets.AddRange(
        [
            new() { Status = AttendanceStatus.Present, HoursObserved = 9m },    // +1 hr (Valid)
            new() { Status = AttendanceStatus.Present, HoursObserved = 8.25m }, // +0.25 hr (Invalid - under 30m)
            new() { Status = AttendanceStatus.Present, HoursObserved = 10m }    // +2 hrs (Valid)
        ]);

        // Act
        var result = _sut.CalculateOvertime(context);

        // Assert
        Assert.Equal(3.0m, result.TotalApprovedOvertimeHours); // 1 + 2 = 3
    }

    [Fact]
    public void CalculateOvertime_ExceedsMonthlyCap_CapsResult()
    {
        // Arrange
        var context = CreateBaseContext();
        context.OvertimePolicy.MaxOvertimeHoursPerMonth = 20m;

        // Add 3 days of 10 hours overtime each = 30 total hours.
        context.TimeSheets.AddRange(
        [
            new() { Status = AttendanceStatus.Present, HoursObserved = 18m },
            new() { Status = AttendanceStatus.Present, HoursObserved = 18m },
            new() { Status = AttendanceStatus.Present, HoursObserved = 18m }
        ]);

        // Act
        var result = _sut.CalculateOvertime(context);

        // Assert
        Assert.Equal(20m, result.TotalApprovedOvertimeHours); // Capped at 20
    }

#endregion

#region 3. Compensation Generation

    [Fact]
    public void CalculateOvertime_MonetaryCompensation_GeneratesAdjustment()
    {
        // Arrange
        var context = CreateBaseContext();
        context.OvertimePolicy.CompensationType = OvertimeCompensationType.Monetary;
        context.OvertimePolicy.PayoutMultiplier = 1.5m;
        context.HourlyRate = 200m;

        context.TimeSheets.Add(new() { Status = AttendanceStatus.Present, HoursObserved = 18m }); // +10 hrs

        // Act
        var result = _sut.CalculateOvertime(context);

        // Assert
        Assert.Equal(10m, result.TotalApprovedOvertimeHours);
        Assert.NotNull(result.MonetaryAdjustment);
        Assert.Null(result.ToilTransaction);

        // 10 hours * 200 rate * 1.5 multiplier = 3000
        Assert.Equal(3000m, result.MonetaryAdjustment!.Amount);
        Assert.Equal(context.OvertimeEarningComponentId, result.MonetaryAdjustment.EarningComponentId);
        Assert.Equal(PayslipLineItemType.Earning, result.MonetaryAdjustment.AdjustmentType);
    }

    [Fact]
    public void CalculateOvertime_MonetaryCompensation_MissingComponentId_Throws()
    {
        // Arrange
        var context = CreateBaseContext();
        context.OvertimePolicy.CompensationType = OvertimeCompensationType.Monetary;
        context.OvertimeEarningComponentId = null; // Missing ID

        context.TimeSheets.Add(new() { Status = AttendanceStatus.Present, HoursObserved = 10m }); // +2 hrs

        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(() => _sut.CalculateOvertime(context));
        Assert.Contains("OvertimeEarningComponentId must be provided", ex.Message);
    }

    [Fact]
    public void CalculateOvertime_ToilCompensation_GeneratesLeaveTransaction()
    {
        // Arrange
        var context = CreateBaseContext();
        context.OvertimePolicy.CompensationType = OvertimeCompensationType.TimeOffInLieu;
        context.AttendancePolicy.FullDayHours = 8m;

        context.TimeSheets.Add(new() { Status = AttendanceStatus.Present, HoursObserved = 20m }); // +12 hrs

        // Act
        var result = _sut.CalculateOvertime(context);

        // Assert
        Assert.Equal(12m, result.TotalApprovedOvertimeHours);
        Assert.NotNull(result.ToilTransaction);
        Assert.Null(result.MonetaryAdjustment);

        // 12 hours / 8 hours per day = 1.5 days credit
        Assert.Equal(1.5m, result.ToilTransaction!.Change);
        Assert.Equal(LeaveTransactionType.Credit, result.ToilTransaction.Type);
        Assert.Equal(LeaveType.CompOff, result.ToilTransaction.LeaveType);
    }

    [Fact]
    public void CalculateOvertime_BothCompensation_GeneratesBoth()
    {
        // Arrange
        var context = CreateBaseContext();
        context.OvertimePolicy.CompensationType = OvertimeCompensationType.Both;
        context.OvertimePolicy.PayoutMultiplier = 2.0m;
        context.HourlyRate = 100m;
        context.AttendancePolicy.FullDayHours = 8m;

        context.TimeSheets.Add(new() { Status = AttendanceStatus.Present, HoursObserved = 12m }); // +4 hrs

        // Act
        var result = _sut.CalculateOvertime(context);

        // Assert
        Assert.Equal(4m, result.TotalApprovedOvertimeHours);

        // Verify Monetary
        Assert.NotNull(result.MonetaryAdjustment);
        Assert.Equal(800m, result.MonetaryAdjustment!.Amount); // 4 * 100 * 2.0 = 800

        // Verify TOIL
        Assert.NotNull(result.ToilTransaction);
        Assert.Equal(0.5m, result.ToilTransaction!.Change); // 4 / 8 = 0.5 days
    }

#endregion
}