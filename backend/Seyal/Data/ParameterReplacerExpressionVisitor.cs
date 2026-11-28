using System.Linq.Expressions;

namespace Seyal.Data;

/// <summary>Replaces references to a specific parameter with another expression.</summary>
internal sealed class ParameterReplacerExpressionVisitor(ParameterExpression source, Expression target)
    : ExpressionVisitor
{
    protected override Expression VisitParameter(ParameterExpression node)
        => node == source ? target : node;
}