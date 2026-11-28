using Seyal.Domain.Enums;
using Seyal.Domain.Services.Payroll;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services.Payroll;

public class PayrollDependencyGraphBuilderTests
{
    private readonly PayrollDependencyGraphBuilder _sut = new();

#region 1. Valid Executions

    [Fact]
    public void BuildExecutionOrder_IndependentComponents_ReturnsAllInAnyOrder()
    {
        // Arrange
        var id1 = Guid.NewGuid();
        var id2 = Guid.NewGuid();
        var id3 = Guid.NewGuid();

        var nodes = new List<ComponentNode>
        {
            new(id1, "basic", PayslipLineItemType.Earning, []),
            new(id2, "transport", PayslipLineItemType.Earning, []),
            new(id3, "medical", PayslipLineItemType.Earning, [])
        };

        // Act
        var result = _sut.BuildExecutionOrder(nodes);

        // Assert
        Assert.Equal(3, result.Count);
        Assert.Contains(id1, result);
        Assert.Contains(id2, result);
        Assert.Contains(id3, result);
    }

    [Fact]
    public void BuildExecutionOrder_LinearDependency_ReturnsInStrictOrder()
    {
        // Arrange
        var basicId = Guid.NewGuid();
        var hraId = Guid.NewGuid();
        var pfId = Guid.NewGuid();

        var nodes = new List<ComponentNode>
        {
            new(pfId, "pf", PayslipLineItemType.Deduction, ["hra"]),
            new(hraId, "hra", PayslipLineItemType.Earning, ["basic"]),
            new(basicId, "basic", PayslipLineItemType.Earning, [])
        };

        // Act
        var result = _sut.BuildExecutionOrder(nodes);

        // Assert
        Assert.Equal(3, result.Count);
        Assert.Equal(basicId, result[0]);
        Assert.Equal(hraId, result[1]);
        Assert.Equal(pfId, result[2]);
    }

    [Fact]
    public void BuildExecutionOrder_ComplexGraph_ResolvesDependenciesCorrectly()
    {
        // Arrange
        var basicId = Guid.NewGuid();
        var hraId = Guid.NewGuid();
        var daId = Guid.NewGuid();
        var pfId = Guid.NewGuid();

        var nodes = new List<ComponentNode>
        {
            new(pfId, "pf", PayslipLineItemType.Deduction, ["hra", "da"]),
            new(hraId, "hra", PayslipLineItemType.Earning, ["basic"]),
            new(daId, "da", PayslipLineItemType.Earning, ["basic"]),
            new(basicId, "basic", PayslipLineItemType.Earning, [])
        };

        // Act
        var result = _sut.BuildExecutionOrder(nodes);

        // Assert
        Assert.Equal(4, result.Count);
        Assert.Equal(basicId, result[0]); // Basic must be first
        Assert.Equal(pfId, result[3]);    // PF must be last

        // HRA and DA can be 1 or 2 depending on the Queue implementation, 
        // but they must both be between Basic and PF.
        Assert.Contains(hraId, new[] { result[1], result[2] });
        Assert.Contains(daId, new[] { result[1], result[2] });
    }

    [Fact]
    public void BuildExecutionOrder_IgnoringSystemVariables_BuildsSuccessfully()
    {
        // Arrange
        var basicId = Guid.NewGuid();

        var nodes = new List<ComponentNode>
        {
            // basic depends on a system variable that isn't in the node list
            new(basicId, "basic", PayslipLineItemType.Earning, ["actual_days_in_a_month"])
        };

        // Act
        var result = _sut.BuildExecutionOrder(nodes);

        // Assert
        Assert.Single(result);
        Assert.Equal(basicId, result[0]);
    }

#endregion

#region 2. Exceptions & Safeguards

    [Fact]
    public void BuildExecutionOrder_SimpleCircularDependency_ThrowsInvalidOperationException()
    {
        // Arrange
        var nodes = new List<ComponentNode>
        {
            new(Guid.NewGuid(), "a", PayslipLineItemType.Earning, ["b"]),
            new(Guid.NewGuid(), "b", PayslipLineItemType.Earning, ["a"])
        };

        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(() => _sut.BuildExecutionOrder(nodes));
        Assert.Contains("Circular dependency detected", ex.Message);
        Assert.Contains("a", ex.Message);
        Assert.Contains("b", ex.Message);
    }

    [Fact]
    public void BuildExecutionOrder_LargeCircularDependency_ThrowsInvalidOperationException()
    {
        // Arrange
        var nodes = new List<ComponentNode>
        {
            new(Guid.NewGuid(), "a", PayslipLineItemType.Earning, ["b"]),
            new(Guid.NewGuid(), "b", PayslipLineItemType.Earning, ["c"]),
            new(Guid.NewGuid(), "c", PayslipLineItemType.Earning, ["d"]),
            new(Guid.NewGuid(), "d", PayslipLineItemType.Earning, ["a"]) // Loop back to A
        };

        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(() => _sut.BuildExecutionOrder(nodes));
        Assert.Contains("Circular dependency detected", ex.Message);
    }

    [Fact]
    public void BuildExecutionOrder_EarningDependsOnTotalGross_ThrowsInvalidOperationException()
    {
        // Arrange
        var nodes = new List<ComponentNode>
        {
            new(Guid.NewGuid(), "performance_bonus", PayslipLineItemType.Earning, ["total_gross"])
        };

        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(() => _sut.BuildExecutionOrder(nodes));
        Assert.Contains("Earning component 'performance_bonus' cannot depend on 'total_gross'", ex.Message);
    }

    [Fact]
    public void BuildExecutionOrder_DeductionDependsOnTotalGross_Succeeds()
    {
        // Arrange
        var tdsId = Guid.NewGuid();
        var nodes = new List<ComponentNode>
        {
            new(tdsId, "tds", PayslipLineItemType.Deduction, ["total_gross"])
        };

        // Act
        var result = _sut.BuildExecutionOrder(nodes);

        // Assert
        Assert.Single(result);
        Assert.Equal(tdsId, result[0]); // Deductions are perfectly fine to depend on total_gross
    }

#endregion
}