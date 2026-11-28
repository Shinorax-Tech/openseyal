using System.Collections.Frozen;
using System.Security.Claims;
using System.Text.Json;

namespace Seyal.Infrastructure.Authentication;

public sealed record UserPermissionScope(bool IsGlobal,
                                         IReadOnlySet<Guid> AllowedBranchIds,
                                         IReadOnlySet<Guid>? DepartmentIds = null,
                                         bool AllowsDirectReportsOnly = false)
{
    public IReadOnlySet<Guid> AllowedDepartmentIds => DepartmentIds ?? FrozenSet<Guid>.Empty;
    public static UserPermissionScope None { get; } = new(false, FrozenSet<Guid>.Empty);

    public bool HasAny
        => IsGlobal || AllowedBranchIds.Count > 0 || AllowedDepartmentIds.Count > 0 || AllowsDirectReportsOnly;

    public bool Allows(Guid branchId)
        => IsGlobal || AllowedBranchIds.Contains(branchId);

    public bool Allows(Guid? branchId, Guid? departmentId, bool isDirectReport = false)
        => IsGlobal ||
           (branchId.HasValue && AllowedBranchIds.Contains(branchId.Value)) ||
           (departmentId.HasValue && AllowedDepartmentIds.Contains(departmentId.Value)) ||
           (AllowsDirectReportsOnly && isDirectReport);
}

public sealed record PermissionScopeClaim(string Permission,
                                          bool IsGlobal,
                                          Guid[] BranchIds,
                                          Guid[]? DepartmentIds = null,
                                          bool AllowsDirectReportsOnly = false);

public static class PermissionScopes
{
    public const string ClaimType = "permission_scope";

    public static UserPermissionScope Read(ClaimsPrincipal? principal, string permission)
        => ReadAll(principal).GetValueOrDefault(permission, UserPermissionScope.None);

    public static IReadOnlyDictionary<string, UserPermissionScope> ReadAll(ClaimsPrincipal? principal)
    {
        if (principal?.Identity?.IsAuthenticated != true)
            return FrozenDictionary<string, UserPermissionScope>.Empty;

        var values = new List<PermissionScopeClaim>();

        foreach (var claim in principal.FindAll(ClaimType))
        {
            try
            {
                var value = JsonSerializer.Deserialize<PermissionScopeClaim>(claim.Value);
                if (!string.IsNullOrWhiteSpace(value?.Permission))
                    values.Add(value);
            }
            catch (JsonException) { }
        }

        return Merge(values);
    }

    internal static IReadOnlyDictionary<string, UserPermissionScope> Merge(IEnumerable<PermissionScopeClaim> values)
        => values.GroupBy(v => v.Permission).ToFrozenDictionary(
            g => g.Key,
            g => new UserPermissionScope(
                g.Any(v => v.IsGlobal),
                g.SelectMany(v => v.BranchIds).Where(x => x != Guid.Empty).ToFrozenSet(),
                g.SelectMany(v => v.DepartmentIds ?? []).Where(x => x != Guid.Empty).ToFrozenSet(),
                g.Any(v => v.AllowsDirectReportsOnly)),
            StringComparer.Ordinal);
}