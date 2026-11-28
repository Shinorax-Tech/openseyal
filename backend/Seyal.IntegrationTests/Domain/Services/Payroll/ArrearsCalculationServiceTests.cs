using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Domain.Services.Payroll;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services.Payroll;

public class ArrearsCalculationServiceTests
{
    private readonly ArrearsCalculationService _sut = new();

    [Fact]
    public void CalculateArrears_SimpleEarning_NoLop_CalculatesDifference()
    {
        // Arrange
        var basicId = Guid.NewGuid();
        var revision = new SalaryRevision
        {
            EffectiveFrom = new(2023, 8, 1),
            Components =
            [
                new() { ComponentId = basicId, ComponentType = PayslipLineItemType.Earning, Value = 15000m }
            ]
        };

        var payslips = new List<PaySlip>
        {
            new()
            {
                Status = PayslipStatus.Paid,
                PayPeriodEnd = new(2023, 8, 31),
                AppliedDivisor = 30,
                TotalLopDays = 0,
                LineItems =
                [
                    new()
                    {
                        ReferenceComponentId = basicId, ComponentType = PayslipLineItemType.Earning, Amount = 10000m
                    }
                ]
            }
        };

        var earningConfigs = new List<EarningComponent>
            { new() { Id = basicId, DisplayName = "Basic", IsProRata = true } };

        // Act
        var result = _sut.CalculateArrears(revision, payslips, earningConfigs, []);

        // Assert
        Assert.Single(result);
        var item = result.First();
        Assert.Equal(basicId, item.ComponentId);
        Assert.Equal(PayslipLineItemType.Earning, item.ComponentType);
        Assert.Equal(5000m, item.ArrearsAmount); // 15000 - 10000
    }

    [Fact]
    public void CalculateArrears_ProratedEarning_AppliesHistoricalLopToNewSalary()
    {
        // Arrange
        var basicId = Guid.NewGuid();
        var revision = new SalaryRevision
        {
            EffectiveFrom = new(2023, 8, 1),
            Components =
            [
                new() { ComponentId = basicId, ComponentType = PayslipLineItemType.Earning, Value = 20000m }
            ]
        };

        var payslips = new List<PaySlip>
        {
            new()
            {
                Status = PayslipStatus.Paid,
                PayPeriodEnd = new(2023, 8, 31),
                AppliedDivisor = 30,
                TotalLopDays = 15, // 50% LOP
                LineItems =
                [
                    new()
                    {
                        ReferenceComponentId = basicId, ComponentType = PayslipLineItemType.Earning, Amount = 5000m
                    }
                ] // Old base was 10k -> 50% = 5k
            }
        };

        var earningConfigs = new List<EarningComponent>
            { new() { Id = basicId, DisplayName = "Basic", IsProRata = true } };

        // Act
        var result = _sut.CalculateArrears(revision, payslips, earningConfigs, []);

        // Assert
        Assert.Single(result);
        Assert.Equal(5000m, result.First().ArrearsAmount); // Expected: 20000 * 0.5 = 10000. Arrear: 10000 - 5000 = 5000
    }

    [Fact]
    public void CalculateArrears_NonProratedEarning_IgnoresHistoricalLop()
    {
        // Arrange
        var bonusId = Guid.NewGuid();
        var revision = new SalaryRevision
        {
            EffectiveFrom = new(2023, 8, 1),
            Components =
            [
                new() { ComponentId = bonusId, ComponentType = PayslipLineItemType.Earning, Value = 10000m }
            ]
        };

        var payslips = new List<PaySlip>
        {
            new()
            {
                Status = PayslipStatus.Paid,
                PayPeriodEnd = new(2023, 8, 31),
                AppliedDivisor = 30,
                TotalLopDays = 15, // 50% LOP
                LineItems =
                [
                    new()
                    {
                        ReferenceComponentId = bonusId, ComponentType = PayslipLineItemType.Earning, Amount = 5000m
                    }
                ]
            }
        };

        // IsProRata = false means the employee gets the full component value regardless of LOP
        var earningConfigs = new List<EarningComponent>
            { new() { Id = bonusId, DisplayName = "Fixed Bonus", IsProRata = false } };

        // Act
        var result = _sut.CalculateArrears(revision, payslips, earningConfigs, []);

        // Assert
        Assert.Single(result);

        // Expected: 10000 (no proration). Arrear: 10000 - 5000 = +5000
        Assert.Equal(5000m, result.First().ArrearsAmount);
    }

    [Fact]
    public void CalculateArrears_RemovedComponent_ResultsInNegativeArrear_Recovery()
    {
        // Arrange
        var basicId = Guid.NewGuid();
        var transportId = Guid.NewGuid();

        var revision = new SalaryRevision
        {
            EffectiveFrom = new(2023, 8, 1),
            Components =
            [
                new() { ComponentId = basicId, ComponentType = PayslipLineItemType.Earning, Value = 12000m }

                // Transport is missing in the new revision
            ]
        };

        var payslips = new List<PaySlip>
        {
            new()
            {
                Status = PayslipStatus.Paid,
                PayPeriodEnd = new(2023, 8, 31),
                AppliedDivisor = 30,
                TotalLopDays = 0,
                LineItems =
                [
                    new()
                    {
                        ReferenceComponentId = basicId, ComponentName = "Basic",
                        ComponentType = PayslipLineItemType.Earning, Amount = 10000m
                    },
                    new()
                    {
                        ReferenceComponentId = transportId, ComponentName = "Transport",
                        ComponentType = PayslipLineItemType.Earning, Amount = 2000m
                    }
                ]
            }
        };

        var earningConfigs = new List<EarningComponent>
            { new() { Id = basicId, DisplayName = "Basic", IsProRata = true } };

        // Act
        var result = _sut.CalculateArrears(revision, payslips, earningConfigs, []);

        // Assert
        Assert.Equal(2, result.Count);

        var basicItem = result.First(r => r.ComponentId == basicId);
        Assert.Equal(2000m, basicItem.ArrearsAmount); // 12000 - 10000 = +2000

        var transportItem = result.First(r => r.ComponentId == transportId);
        Assert.Equal(-2000m, transportItem.ArrearsAmount); // Expected = 0. Actual = 2000. Arrear = -2000 (Recovery)
    }

    [Fact]
    public void CalculateArrears_DeductionComponent_CalculatesDifferenceWithoutProration()
    {
        // Arrange
        var pfId = Guid.NewGuid();
        var revision = new SalaryRevision
        {
            EffectiveFrom = new(2023, 8, 1),
            Components =
            [
                new() { ComponentId = pfId, ComponentType = PayslipLineItemType.Deduction, Value = 1800m }
            ]
        };

        var payslips = new List<PaySlip>
        {
            new()
            {
                Status = PayslipStatus.Paid,
                PayPeriodEnd = new(2023, 8, 31),
                AppliedDivisor = 30,
                TotalLopDays = 15,
                LineItems =
                [
                    new() { ReferenceComponentId = pfId, ComponentType = PayslipLineItemType.Deduction, Amount = 1200m }
                ]
            }
        };

        var deductionConfigs = new List<DeductionComponent> { new() { Id = pfId, DeductionName = "PF Deduction" } };

        // Act
        var result = _sut.CalculateArrears(revision, payslips, [], deductionConfigs);

        // Assert
        Assert.Single(result);
        var item = result.First();
        Assert.Equal(PayslipLineItemType.Deduction, item.ComponentType);
        Assert.Equal(600m, item.ArrearsAmount); // 1800 - 1200. Positive deduction arrear means they owe more.
    }

    [Fact]
    public void CalculateArrears_MultipleMonths_AggregatesProperly()
    {
        // Arrange
        var basicId = Guid.NewGuid();
        var revision = new SalaryRevision
        {
            EffectiveFrom = new(2023, 7, 1), // Retroactive for 2 months
            Components =
            [
                new() { ComponentId = basicId, ComponentType = PayslipLineItemType.Earning, Value = 12000m }
            ]
        };

        var payslips = new List<PaySlip>
        {
            new()
            {
                Status = PayslipStatus.Paid,
                PayPeriodEnd = new(2023, 7, 31),
                AppliedDivisor = 30, TotalLopDays = 0,
                LineItems =
                [
                    new()
                    {
                        ReferenceComponentId = basicId, ComponentType = PayslipLineItemType.Earning, Amount = 10000m
                    }
                ]
            },
            new()
            {
                Status = PayslipStatus.Paid,
                PayPeriodEnd = new(2023, 8, 31),
                AppliedDivisor = 30, TotalLopDays = 0,
                LineItems =
                [
                    new()
                    {
                        ReferenceComponentId = basicId, ComponentType = PayslipLineItemType.Earning, Amount = 10000m
                    }
                ]
            }
        };

        var earningConfigs = new List<EarningComponent>
            { new() { Id = basicId, DisplayName = "Basic", IsProRata = true } };

        // Act
        var result = _sut.CalculateArrears(revision, payslips, earningConfigs, []);

        // Assert
        Assert.Single(result);
        Assert.Equal(4000m, result.First().ArrearsAmount); // (12000-10000) * 2
    }

    [Fact]
    public void CalculateArrears_EffectiveDateFiltering_IgnoresPayslipsBeforeEffectiveDate()
    {
        // Arrange
        var basicId = Guid.NewGuid();
        var revision = new SalaryRevision
        {
            EffectiveFrom = new(2023, 8, 1), // Only affects August onwards
            Components =
            [
                new() { ComponentId = basicId, ComponentType = PayslipLineItemType.Earning, Value = 15000m }
            ]
        };

        var payslips = new List<PaySlip>
        {
            new()
            {
                Status = PayslipStatus.Paid,
                PayPeriodEnd = new(2023, 7, 31), // Should be ignored
                AppliedDivisor = 30, TotalLopDays = 0,
                LineItems =
                [
                    new()
                    {
                        ReferenceComponentId = basicId, ComponentType = PayslipLineItemType.Earning, Amount = 10000m
                    }
                ]
            },
            new()
            {
                Status = PayslipStatus.Paid,
                PayPeriodEnd = new(2023, 8, 31), // Should be processed
                AppliedDivisor = 30, TotalLopDays = 0,
                LineItems =
                [
                    new()
                    {
                        ReferenceComponentId = basicId, ComponentType = PayslipLineItemType.Earning, Amount = 10000m
                    }
                ]
            }
        };

        var earningConfigs = new List<EarningComponent>
            { new() { Id = basicId, DisplayName = "Basic", IsProRata = true } };

        // Act
        var result = _sut.CalculateArrears(revision, payslips, earningConfigs, []);

        // Assert
        Assert.Single(result);
        Assert.Equal(5000m, result.First().ArrearsAmount); // Only August difference is calculated
    }
}