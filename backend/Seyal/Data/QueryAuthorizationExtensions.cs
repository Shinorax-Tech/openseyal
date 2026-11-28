using System.Linq.Expressions;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Data;

/// <summary>Operation-specific selectors shared by list, detail, and mutation lookup queries.</summary>
public static class QueryAuthorizationExtensions
{
    public static IQueryable<Employee> AuthorizeScopeAtDate(this IQueryable<Employee> query,
                                                            ICurrentUserService user,
                                                            string permission,
                                                            DateOnly date)
        => query.ApplyBranchScope(
            user,
            permission,
            e => e.Assignments
                  .Where(a => a.CancelledAt == null &&
                              a.EffectiveFrom <= date &&
                              (a.EffectiveTo == null || date < a.EffectiveTo))
                  .Select(a => (Guid?)a.BranchId).FirstOrDefault(),
            department: e => e.Assignments.Where(a => a.CancelledAt == null &&
                                                      a.EffectiveFrom <= date &&
                                                      (a.EffectiveTo == null || date < a.EffectiveTo))
                              .Select(a => a.DepartmentId).FirstOrDefault());

    public static IQueryable<T> AuthorizeAnyScope<T>(this IQueryable<T> query,
                                                     ICurrentUserService user,
                                                     string[] permissions,
                                                     bool includeSelf = false,
                                                     bool includeDirectReports = false,
                                                     bool includeOrganizationDefaults = false,
                                                     bool includeApprovals = true) where T : class
    {
        var scopes = permissions.Select(user.GetScope).ToArray();
        var scope = new UserPermissionScope(
            scopes.Any(s => s.IsGlobal),
            scopes.SelectMany(s => s.AllowedBranchIds).ToHashSet(),
            scopes.SelectMany(s => s.AllowedDepartmentIds).ToHashSet(),
            scopes.Any(s => s.AllowsDirectReportsOnly));

        return query.AuthorizeScope(
            new ScopeActor(user, scope),
            "",
            includeSelf,
            includeDirectReports,
            includeOrganizationDefaults,
            includeApprovals);
    }

    public static IQueryable<T> AuthorizeScope<T>(this IQueryable<T> query,
                                                  ICurrentUserService user,
                                                  string permission,
                                                  bool includeSelf = false,
                                                  bool includeDirectReports = false,
                                                  bool includeOrganizationDefaults = false,
                                                  bool includeApprovals = true) where T : class
    {
        var parameter = Expression.Parameter(typeof(T), "resource");
        Expression branch;
        var branchProperty = ScopeProperties<T>.Branch;

        if (typeof(T) == typeof(Branch))
            branch = Expression.Convert(Expression.Property(parameter, "Id"), typeof(Guid?));
        else if (typeof(T) == typeof(Employee))
            branch = CurrentBranch(parameter, user.ScopeDate);
        else if (branchProperty != null)
            branch = Expression.Convert(Expression.Property(parameter, branchProperty), typeof(Guid?));
        else if (typeof(T) == typeof(Designation))
        {
            branch = Expression.Convert(
                Expression.Property(Expression.Property(parameter, "Department"), "BranchId"),
                typeof(Guid?));
        }
        else if (ScopeProperties<T>.Employee != null)
            branch = CurrentBranch(Expression.Property(parameter, "Employee"), user.ScopeDate);
        else
            throw new InvalidOperationException($"{typeof(T).Name} has no branch access selector.");

        Expression<Func<T, Guid?>>? employee = null;
        Expression<Func<T, bool>>? directReport = null;
        Expression<Func<T, Guid?>>? department = null;

        if (typeof(T) == typeof(Employee))
            department = Expression.Lambda<Func<T, Guid?>>(CurrentDepartment(parameter, user.ScopeDate), parameter);
        else if (typeof(T) == typeof(Department))
        {
            department = Expression.Lambda<Func<T, Guid?>>(
                Expression.Convert(Expression.Property(parameter, "Id"), typeof(Guid?)),
                parameter);
        }
        else if (ScopeProperties<T>.Department != null)
        {
            department = Expression.Lambda<Func<T, Guid?>>(
                Expression.Convert(Expression.Property(parameter, "DepartmentId"), typeof(Guid?)),
                parameter);
        }
        else if (ScopeProperties<T>.Employee != null)
        {
            department = Expression.Lambda<Func<T, Guid?>>(
                CurrentDepartment(Expression.Property(parameter, "Employee"), user.ScopeDate),
                parameter);
        }

        if (includeSelf)
        {
            var id = Expression.Property(parameter, typeof(T) == typeof(Employee) ? "Id" : "EmployeeId");
            employee = Expression.Lambda<Func<T, Guid?>>(Expression.Convert(id, typeof(Guid?)), parameter);
        }

        if ((includeDirectReports || user.GetScope(permission).AllowsDirectReportsOnly) &&
            user.EmployeeId.HasValue &&
            (typeof(T) == typeof(Employee) || ScopeProperties<T>.Employee != null))
        {
            var person = typeof(T) == typeof(Employee)
                             ? (Expression)parameter
                             : Expression.Property(parameter, "Employee");
            Expression<Func<Employee, bool>> reports = e => e.Supervisors.Any(s => s.SupervisorId == user.EmployeeId);
            directReport = Expression.Lambda<Func<T, bool>>(
                new ParameterReplacerExpressionVisitor(reports.Parameters[0], person).Visit(reports.Body),
                parameter);
        }

        var scoped = query.ApplyBranchScope(
            user,
            permission,
            Expression.Lambda<Func<T, Guid?>>(branch, parameter),
            employee,
            null,
            includeOrganizationDefaults,
            department,
            directReport);

        if (includeApprovals && typeof(IApprovalRequest).IsAssignableFrom(typeof(T)) && user.EmployeeId.HasValue)
        {
            var actor = user.EmployeeId.Value;
            var entity = Expression.Parameter(typeof(T), "request");
            Expression<Func<IApprovalRequest, bool>> assigned = r =>
                r.ApprovalRounds.Any(a => a.IsCurrent && a.Steps.Any(s => s.ApproverEmployeeId == actor));
            var body = new ParameterReplacerExpressionVisitor(assigned.Parameters[0], entity).Visit(assigned.Body);

            if (ReferenceEquals(scoped.Expression, query.Expression))
                return query;

            var where = (MethodCallExpression)scoped.Expression;
            var predicate = (LambdaExpression)((UnaryExpression)where.Arguments[1]).Operand;
            var administrative =
                new ParameterReplacerExpressionVisitor(predicate.Parameters[0], entity).Visit(predicate.Body);

            return query.Where(Expression.Lambda<Func<T, bool>>(Expression.OrElse(administrative, body), entity));
        }

        return scoped;
    }

    private static Expression CurrentDepartment(Expression employee, DateOnly date)
    {
        Expression<Func<Employee, Guid?>> selector = e => e.Assignments
                                                           .Where(a => a.CancelledAt == null &&
                                                                       ((a.EffectiveFrom <= date &&
                                                                         (a.EffectiveTo == null ||
                                                                          date < a.EffectiveTo)) ||
                                                                        (date < e.JoinedAt &&
                                                                         a.EffectiveFrom == e.JoinedAt)))
                                                           .Select(a => a.DepartmentId).FirstOrDefault();

        return new ParameterReplacerExpressionVisitor(selector.Parameters[0], employee).Visit(selector.Body);
    }

    private static Expression CurrentBranch(Expression employee, DateOnly date)
    {
        Expression<Func<Employee, Guid?>> selector = e => e.Assignments
                                                           .Where(a => a.CancelledAt == null &&
                                                                       ((a.EffectiveFrom <= date &&
                                                                         (a.EffectiveTo == null ||
                                                                          date < a.EffectiveTo)) ||
                                                                        (date < e.JoinedAt &&
                                                                         a.EffectiveFrom == e.JoinedAt)))
                                                           .Select(a => (Guid?)a.BranchId).FirstOrDefault();

        return new ParameterReplacerExpressionVisitor(selector.Parameters[0], employee).Visit(selector.Body);
    }

    public static IQueryable<T> ApplyBranchScope<T>(this IQueryable<T> query,
                                                    ICurrentUserService user,
                                                    string permission,
                                                    Expression<Func<T, Guid?>> branch,
                                                    Expression<Func<T, Guid?>>? employee = null,
                                                    Expression<Func<T, Guid?>>? supervisor = null,
                                                    bool includeOrganizationDefaults = false,
                                                    Expression<Func<T, Guid?>>? department = null,
                                                    Expression<Func<T, bool>>? directReport = null) where T : class
        => query.ApplyBranchScope(
            user.GetScope(permission),
            user.EmployeeId,
            branch,
            employee,
            supervisor,
            includeOrganizationDefaults,
            department,
            directReport);

    public static IQueryable<T> ApplyBranchScope<T>(this IQueryable<T> query,
                                                    UserPermissionScope scope,
                                                    Guid? actorId,
                                                    Expression<Func<T, Guid?>> branch,
                                                    Expression<Func<T, Guid?>>? employee = null,
                                                    Expression<Func<T, Guid?>>? supervisor = null,
                                                    bool includeOrganizationDefaults = false,
                                                    Expression<Func<T, Guid?>>? department = null,
                                                    Expression<Func<T, bool>>? directReport = null) where T : class
    {
        if (scope.IsGlobal)
            return query;

        var parameter = branch.Parameters[0];
        var branches = scope.AllowedBranchIds.ToArray();
        var value = branch.Body;
        Expression predicate = Expression.AndAlso(
            Expression.Property(value, nameof(Nullable<Guid>.HasValue)),
            Expression.Call(
                typeof(Enumerable),
                nameof(Enumerable.Contains),
                [typeof(Guid)],
                Expression.Constant(branches),
                Expression.Property(value, nameof(Nullable<Guid>.Value))));
        if (includeOrganizationDefaults && branches.Length > 0)
            predicate = Expression.OrElse(predicate, Expression.Equal(value, Expression.Constant(null, typeof(Guid?))));

        if (department != null)
        {
            var body =
                new ParameterReplacerExpressionVisitor(department.Parameters[0], parameter).Visit(department.Body);
            var departments = scope.AllowedDepartmentIds.ToArray();
            predicate = Expression.OrElse(
                predicate,
                Expression.AndAlso(
                    Expression.Property(body, "HasValue"),
                    Expression.Call(
                        typeof(Enumerable),
                        "Contains",
                        [typeof(Guid)],
                        Expression.Constant(departments),
                        Expression.Property(body, "Value"))));
        }

        if (directReport != null && actorId.HasValue)
        {
            predicate = Expression.OrElse(
                predicate,
                new ParameterReplacerExpressionVisitor(directReport.Parameters[0], parameter)
                    .Visit(directReport.Body));
        }

        if (actorId.HasValue)
        {
            foreach (var selector in new[] { employee, supervisor })
            {
                if (selector is null)
                    continue;

                var body =
                    new ParameterReplacerExpressionVisitor(selector.Parameters[0], parameter).Visit(selector.Body);
                predicate = Expression.OrElse(
                    predicate,
                    Expression.Equal(body, Expression.Constant(actorId, typeof(Guid?))));
            }
        }

        return query.Where(Expression.Lambda<Func<T, bool>>(predicate, parameter));
    }

    // Cache discovery once per resource type. Expressions continue to target concrete mapped
    // properties, so nullable interface adapters and dated Employee getters never enter SQL.
    private static class ScopeProperties<T>
    {
        public static readonly PropertyInfo? Branch = typeof(T).GetProperty("BranchId");
        public static readonly PropertyInfo? Department = typeof(T).GetProperty("DepartmentId");
        public static readonly PropertyInfo? Employee = typeof(T).GetProperty("Employee");
    }

    private sealed class ScopeActor(ICurrentUserService user, UserPermissionScope scope) : ICurrentUserService
    {
        public string? ClerkId => user.ClerkId;
        public Guid? UserId => user.UserId;
        public Guid? OrganizationId => user.OrganizationId;
        public Guid? EmployeeId => user.EmployeeId;
        public bool IsAuthenticated => user.IsAuthenticated;
        public DateOnly ScopeDate => user.ScopeDate;
        public DateTime UtcNow => user.UtcNow;

        public UserPermissionScope GetScope(string permission)
            => scope;
    }
}