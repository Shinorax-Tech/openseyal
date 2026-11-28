using System.Globalization;
using System.Security.Claims;

namespace Seyal.Infrastructure.Authentication;

public interface ICurrentUserService
{
    string? ClerkId { get; }
    Guid? UserId { get; }
    Guid? OrganizationId { get; }
    Guid? EmployeeId { get; }
    bool IsAuthenticated { get; }
    DateTime UtcNow => DateTime.UtcNow;
    DateOnly ScopeDate => DateOnly.FromDateTime(DateTime.UtcNow);

    bool HasPermission(string permission)
        => GetScope(permission).HasAny;

    UserPermissionScope GetScope(string permission)
        => UserPermissionScope.None;

    bool CanAccessBranch(Guid branchId, string permission)
        => GetScope(permission).Allows(branchId);

    bool CanAccess(string permission, Guid? branchId, Guid? departmentId = null, bool isSelf = false)
        => (isSelf && EmployeeId.HasValue) || GetScope(permission).Allows(branchId, departmentId);

    void EnsureScope(string permission, Guid? branchId, Guid? departmentId = null, bool isSelf = false)
    {
        if (!CanAccess(permission, branchId, departmentId, isSelf))
        {
            throw new ApiException(
                403,
                $"You do not have '{permission}' permission for the target branch or department.");
        }
    }
}

public class CurrentUserService(IHttpContextAccessor httpContextAccessor, TimeProvider clock) : ICurrentUserService
{
    private ClaimsPrincipal? _cachedPrincipal;
    private IReadOnlyDictionary<string, UserPermissionScope>? _cachedScopes;
    public bool IsAuthenticated => httpContextAccessor.HttpContext?.User.Identity?.IsAuthenticated ?? false;

    // "sub" claim contains the Clerk User ID
    public string? ClerkId => httpContextAccessor.HttpContext?.User.FindFirst("sub")?.Value;

    public Guid? UserId => GetGuidClaim("seyal_user_id");
    public Guid? OrganizationId => GetGuidClaim("organization_id");
    public Guid? EmployeeId => GetGuidClaim("employee_id");

    public DateTime UtcNow => clock.GetUtcNow().UtcDateTime;

    public DateOnly ScopeDate
        => DateOnly.TryParse(
               httpContextAccessor.HttpContext?.User.FindFirst("organization_date")?.Value,
               CultureInfo.InvariantCulture,
               out var date)
               ? date
               : DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    public UserPermissionScope GetScope(string permission)
    {
        var principal = httpContextAccessor.HttpContext?.User;

        if (_cachedScopes == null || !ReferenceEquals(_cachedPrincipal, principal))
        {
            _cachedPrincipal = principal;
            _cachedScopes = PermissionScopes.ReadAll(principal);
        }

        return _cachedScopes.GetValueOrDefault(permission, UserPermissionScope.None);
    }

    public bool HasPermission(string permission)
    {
        var scope = GetScope(permission);

        return scope.HasAny;
    }

    public bool CanAccessBranch(Guid branchId, string permission)
        => GetScope(permission).Allows(branchId);

    public bool CanAccess(string permission, Guid? branchId, Guid? departmentId = null, bool isSelf = false)
        => (isSelf && EmployeeId.HasValue) || GetScope(permission).Allows(branchId, departmentId);

    public void EnsureScope(string permission, Guid? branchId, Guid? departmentId = null, bool isSelf = false)
    {
        if (!CanAccess(permission, branchId, departmentId, isSelf))
        {
            throw new ApiException(
                403,
                $"You do not have '{permission}' permission for the target branch or department.");
        }
    }

    private Guid? GetGuidClaim(string claimType)
    {
        var claimValue = httpContextAccessor.HttpContext?.User.FindFirst(claimType)?.Value;

        if (Guid.TryParse(claimValue, out var guid))
            return guid;

        return null;
    }
}