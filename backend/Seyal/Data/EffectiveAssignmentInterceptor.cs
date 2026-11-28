using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Seyal.Domain.Entities;

namespace Seyal.Data;

public static class AssignmentSql
{
    public static DateOnly OrganizationDate(Guid organizationId)
        => throw new InvalidOperationException("SQL function only.");
}

/// <summary>Translates derived current organization properties to assignment subqueries; it adds no branch access filter.</summary>
public sealed class EffectiveAssignmentInterceptor
    : IQueryExpressionInterceptor, IMaterializationInterceptor
{
    private static readonly HashSet<string> _derivedMembers =
    [
        "BranchId", "DepartmentId", "DesignationId", "ShiftId", "WorkWeekProfileId", "Branch", "Department",
        "Designation", "Shift", "WorkWeekProfile"
    ];

    public object InitializedInstance(MaterializationInterceptionData materializationData, object entity)
    {
        if (entity is Employee employee)
        {
            employee.AssignmentInstant = (materializationData.Context as AppDbContext)?.Clock.GetUtcNow() ??
                                         DateTimeOffset.UtcNow;
        }

        return entity;
    }

    public Expression QueryCompilationStarting(Expression queryExpression, QueryExpressionEventData eventData)
        => new AssignmentVisitor(null).Visit(queryExpression);

    private sealed class AssignmentVisitor(DateOnly? date) : ExpressionVisitor
    {
        protected override Expression VisitMember(MemberExpression node)
        {
            if (node.Member.DeclaringType != typeof(Employee) || !_derivedMembers.Contains(node.Member.Name))
                return base.VisitMember(node);

            var employee = Visit(node.Expression)!;
            var assignment = Expression.Parameter(typeof(EmployeeAssignment), "assignment");
            var effectiveDate = date.HasValue
                                    ? (Expression)Expression.Constant(date.Value)
                                    : Expression.Call(
                                        typeof(AssignmentSql).GetMethod(nameof(AssignmentSql.OrganizationDate))!,
                                        Expression.Property(employee, "OrganizationId"));
            var end = Expression.Property(assignment, "EffectiveTo");
            var predicate = Expression.AndAlso(
                Expression.Equal(
                    Expression.Property(assignment, "CancelledAt"),
                    Expression.Constant(null, typeof(DateTime?))),
                Expression.OrElse(
                    Expression.AndAlso(
                        Expression.LessThanOrEqual(Expression.Property(assignment, "EffectiveFrom"), effectiveDate),
                        Expression.OrElse(
                            Expression.Equal(end, Expression.Constant(null, typeof(DateOnly?))),
                            Expression.LessThan(effectiveDate, Expression.Property(end, "Value")))),
                    Expression.AndAlso(
                        Expression.LessThan(effectiveDate, Expression.Property(employee, "JoinedAt")),
                        Expression.Equal(
                            Expression.Property(assignment, "EffectiveFrom"),
                            Expression.Property(employee, "JoinedAt")))));
            var where = Expression.Call(
                typeof(Enumerable),
                "Where",
                [typeof(EmployeeAssignment)],
                Expression.Property(employee, "Assignments"),
                Expression.Lambda(predicate, assignment));
            Expression selected = Expression.Property(assignment, node.Member.Name);
            if (selected.Type != node.Type)
                selected = Expression.Convert(selected, node.Type);
            var select = Expression.Call(
                typeof(Enumerable),
                "Select",
                [typeof(EmployeeAssignment), node.Type],
                where,
                Expression.Lambda(selected, assignment));

            return Expression.Call(typeof(Enumerable), "FirstOrDefault", [node.Type], select);
        }

        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (node.Method.DeclaringType == typeof(EntityFrameworkQueryableExtensions) &&
                node.Method.Name is "Include" or "ThenInclude" &&
                DerivedInclude(node))
            {
                var path = new List<string>();
                var source = IncludePath(node, path);
                var include = typeof(EntityFrameworkQueryableExtensions).GetMethods()
                                                                        .Single(m => m.Name == "Include" &&
                                                                            m.GetParameters()[1].ParameterType ==
                                                                            typeof(string))
                                                                        .MakeGenericMethod(
                                                                            node.Method.GetGenericArguments()[0]);

                return Expression.Call(include, Visit(source), Expression.Constant(string.Join('.', path)));
            }

            return base.VisitMethodCall(node);
        }

        private static Expression IncludePath(MethodCallExpression node, List<string> path)
        {
            var source = node.Method.Name == "ThenInclude"
                             ? IncludePath((MethodCallExpression)node.Arguments[0], path)
                             : node.Arguments[0];
            var lambda = (LambdaExpression)((UnaryExpression)node.Arguments[1]).Operand;
            var members = new Stack<MemberExpression>();
            for (var member = lambda.Body as MemberExpression;
                 member != null;
                 member = member.Expression as MemberExpression)
                members.Push(member);

            foreach (var member in members)
            {
                if (member.Member.DeclaringType == typeof(Employee) && _derivedMembers.Contains(member.Member.Name))
                    path.Add(nameof(Employee.Assignments));
                path.Add(member.Member.Name);
            }

            return source;
        }

        private static bool DerivedInclude(MethodCallExpression node)
        {
            if (node.Arguments.Count > 1)
            {
                var probe = new DerivedProbe();
                probe.Visit(node.Arguments[1]);

                if (probe.Found)
                    return true;
            }

            return node.Method.Name == "ThenInclude" &&
                   node.Arguments[0] is MethodCallExpression parent &&
                   DerivedInclude(parent);
        }
    }

    private sealed class DerivedProbe : ExpressionVisitor
    {
        public bool Found { get; private set; }

        protected override Expression VisitMember(MemberExpression node)
        {
            Found |= node.Member.DeclaringType == typeof(Employee) && _derivedMembers.Contains(node.Member.Name);

            return base.VisitMember(node);
        }
    }
}