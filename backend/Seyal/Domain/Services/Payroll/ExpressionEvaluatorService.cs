using System.Globalization;
using NCalc;

namespace Seyal.Domain.Services.Payroll;

public interface IExpressionEvaluatorService
{
    /// <summary>
    /// Evaluates a string math expression using the provided variables.
    /// Supports NCalc functions like IF(), ROUND(), FLOOR(), CEILING(), MAX(), MIN().
    /// </summary>
    decimal Evaluate(string expression, Dictionary<string, decimal> variables);
}

public class ExpressionEvaluatorService : IExpressionEvaluatorService
{
    public decimal Evaluate(string expression, Dictionary<string, decimal> variables)
    {
        if (string.IsNullOrWhiteSpace(expression))
            return 0m;

        var e = new Expression(expression, ExpressionOptions.IgnoreCaseAtBuiltInFunctions);

        var caseInsensitiveVars = new Dictionary<string, decimal>(variables, StringComparer.OrdinalIgnoreCase);

        e.EvaluateParameter += (name, args) =>
        {
            if (caseInsensitiveVars.TryGetValue(name, out var val))
                args.Result = val;
        };

        var result = e.Evaluate();

        return Convert.ToDecimal(result, CultureInfo.InvariantCulture);
    }
}