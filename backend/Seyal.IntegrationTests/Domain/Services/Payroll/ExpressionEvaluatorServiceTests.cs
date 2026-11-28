using Seyal.Domain.Services.Payroll;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services.Payroll;

public class ExpressionEvaluatorServiceTests
{
    private readonly ExpressionEvaluatorService _sut = new();

#region 4. Complex / Nested Formulas

    [Fact]
    public void Evaluate_NestedFormula_CalculatesEsiCorrectly()
    {
        // Arrange
        const string expression = "IF(gross > 21000, 0, CEILING(gross * 0.0075))";
        var variables = new Dictionary<string, decimal>
        {
            ["gross"] = 15000m
        };

        // Act
        var result = _sut.Evaluate(expression, variables);

        // Assert
        Assert.Equal(113m, result);
    }

#endregion

#region 1. Basic Arithmetic & Variable Injection

    [Fact]
    public void Evaluate_SimpleAddition_CalculatesCorrectly()
    {
        // Arrange
        const string expression = "basic + hra + special_allowance";
        var variables = new Dictionary<string, decimal>
        {
            ["basic"] = 15000m,
            ["hra"] = 7500m,
            ["special_allowance"] = 2500m
        };

        // Act
        var result = _sut.Evaluate(expression, variables);

        // Assert
        Assert.Equal(25000m, result);
    }

    [Fact]
    public void Evaluate_OperatorPrecedence_RespectsStandardOrder()
    {
        // Arrange
        const string expression = "basic + allowance * multiplier";
        var variables = new Dictionary<string, decimal>
        {
            ["basic"] = 10000m,
            ["allowance"] = 2000m,
            ["multiplier"] = 2m
        };

        // Act
        var result = _sut.Evaluate(expression, variables);

        // Assert
        Assert.Equal(14000m, result); // (2000 * 2) + 10000 = 14000
    }

#endregion

#region 2. Logical Operators & Conditionals

    [Fact]
    public void Evaluate_IfCondition_TrueBranch_ReturnsExpectedValue()
    {
        // Arrange
        const string expression = "IF(actual_days > 20, 5000, 0)";
        var variables = new Dictionary<string, decimal>
        {
            ["actual_days"] = 22m
        };

        // Act
        var result = _sut.Evaluate(expression, variables);

        // Assert
        Assert.Equal(5000m, result);
    }

    [Fact]
    public void Evaluate_IfCondition_FalseBranch_EvaluatesInnerCalculation()
    {
        // Arrange
        const string expression = "IF(gross <= 15000, gross * 0.12, 15000 * 0.12)";
        var variables = new Dictionary<string, decimal>
        {
            ["gross"] = 50000m
        };

        // Act
        var result = _sut.Evaluate(expression, variables);

        // Assert
        Assert.Equal(1800m, result); // 15000 * 0.12 = 1800
    }

#endregion

#region 3. Math Functions

    [Fact]
    public void Evaluate_RoundFunction_RoundsToSpecifiedDecimals()
    {
        // Arrange
        const string expression = "ROUND(total_gross / 3, 2)";
        var variables = new Dictionary<string, decimal>
        {
            ["total_gross"] = 10000m
        };

        // Act
        var result = _sut.Evaluate(expression, variables);

        // Assert
        Assert.Equal(3333.33m, result);
    }

    [Fact]
    public void Evaluate_MinFunction_CapsAtUpperBoundary()
    {
        // Arrange
        const string expression = "MIN(basic, 15000)";
        var variables = new Dictionary<string, decimal>
        {
            ["basic"] = 25000m
        };

        // Act
        var result = _sut.Evaluate(expression, variables);

        // Assert
        Assert.Equal(15000m, result);
    }

    [Fact]
    public void Evaluate_CeilingFunction_RoundsUpToNearestInteger()
    {
        // Arrange
        const string expression = "CEILING(gross * 0.0075)";
        var variables = new Dictionary<string, decimal>
        {
            ["gross"] = 15000m
        };

        // Act
        var result = _sut.Evaluate(expression, variables);

        // Assert
        Assert.Equal(113m, result); // 15000 * 0.0075 = 112.5 -> Ceiling = 113
    }

#endregion

#region 5. Case Sensitivity Tests

    [Theory, InlineData("if(actual_days > 20, 5000, 0)"), InlineData("IF(actual_days > 20, 5000, 0)"),
     InlineData("If(actual_days > 20, 5000, 0)")]
    public void Evaluate_BuiltInFunction_CaseInsensitive_EvaluatesCorrectly(string expression)
    {
        // Arrange
        var variables = new Dictionary<string, decimal>
        {
            ["actual_days"] = 22m
        };

        // Act
        var result = _sut.Evaluate(expression, variables);

        // Assert
        Assert.Equal(5000m, result);
    }

    [Theory, InlineData("BASIC + HRA"), InlineData("Basic + Hra"), InlineData("basic + hra")]
    public void Evaluate_Variables_CaseInsensitive_EvaluatesCorrectly(string expression)
    {
        // Arrange
        var variables = new Dictionary<string, decimal>
        {
            ["basic"] = 10000m,
            ["hra"] = 5000m
        };

        // Act
        var result = _sut.Evaluate(expression, variables);

        // Assert
        Assert.Equal(15000m, result);
    }

#endregion

#region 6. Edge Cases & Safeguards

    [Theory, InlineData(""), InlineData("   "), InlineData(null)]
    public void Evaluate_NullOrWhitespace_ReturnsZero(string? expression)
    {
        // Act
        var result = _sut.Evaluate(expression!, []);

        // Assert
        Assert.Equal(0m, result);
    }

    [Fact]
    public void Evaluate_DivideByZero_ThrowsException()
    {
        // Arrange
        const string expression = "basic / lop_days";
        var variables = new Dictionary<string, decimal>
        {
            ["basic"] = 10000m,
            ["lop_days"] = 0m
        };

        // Act & Assert
        Assert.ThrowsAny<Exception>(() => _sut.Evaluate(expression, variables));
    }

    [Fact]
    public void Evaluate_MissingVariableInDictionary_ThrowsException()
    {
        // Arrange
        const string expression = "basic + undefined_var";
        var variables = new Dictionary<string, decimal>
        {
            ["basic"] = 10000m
        };

        // Act & Assert
        Assert.ThrowsAny<Exception>(() => _sut.Evaluate(expression, variables));
    }

#endregion
}