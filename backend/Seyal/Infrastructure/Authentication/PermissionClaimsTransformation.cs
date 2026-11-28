using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Seyal.Domain.Services;

namespace Seyal.Infrastructure.Authentication;

public class PermissionClaimsTransformation(IUserContextService userContextService,
                                            IPermissionCacheService permissionCache,
                                            IEmployeeAssignmentService assignments) : IClaimsTransformation
{
    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity?.IsAuthenticated != true || principal.HasClaim(c => c.Type == "permissions_loaded"))
            return principal;

        var clerkId = principal.FindFirst("sub")?.Value;

        if (!string.IsNullOrEmpty(clerkId))
        {
            var context = await userContextService.GetUserContextAsync(clerkId);

            if (context != null)
            {
                var clone = principal.Clone();
                var identity = (ClaimsIdentity)clone.Identity!;

                var claimsToRemove = identity
                                     .FindAll(c => c.Type is "seyal_user_id" or
                                                             "organization_id" or
                                                             "employee_id" or
                                                             "permissions" or
                                                             "permission_scope" or
                                                             "organization_date").ToList();
                foreach (var claim in claimsToRemove)
                    identity.RemoveClaim(claim);

                identity.AddClaim(new("seyal_user_id", context.UserId.ToString()));

                if (context.OrganizationId.HasValue)
                    identity.AddClaim(new("organization_id", context.OrganizationId.Value.ToString()));

                if (context.EmployeeId.HasValue)
                    identity.AddClaim(new("employee_id", context.EmployeeId.Value.ToString()));

                if (context.OrganizationId.HasValue)
                {
                    identity.AddClaim(
                        new(
                            "organization_date",
                            (await assignments.TodayAsync(context.OrganizationId.Value)).ToString(
                                "yyyy-MM-dd",
                                CultureInfo.InvariantCulture)));
                    var permissions = await permissionCache.GetUserScopesAsync(
                                          context.OrganizationId.Value,
                                          context.UserId);

                    foreach (var permission in permissions)
                    {
                        identity.AddClaim(new("permissions", permission.Key));
                        identity.AddClaim(
                            new(
                                PermissionScopes.ClaimType,
                                JsonSerializer.Serialize(
                                    new PermissionScopeClaim(
                                        permission.Key,
                                        permission.Value.IsGlobal,
                                        permission.Value.AllowedBranchIds.ToArray(),
                                        permission.Value.AllowedDepartmentIds.ToArray(),
                                        permission.Value.AllowsDirectReportsOnly))));
                    }
                }

                identity.AddClaim(new("permissions_loaded", "true"));

                return clone;
            }
        }

        // Fallback: Check if claims were already present in incoming token (for mocked test tokens)
        var userIdClaim = principal.FindFirst("seyal_user_id")?.Value;
        var organizationIdClaim = principal.FindFirst("organization_id")?.Value;

        if (Guid.TryParse(userIdClaim, out var userId) && Guid.TryParse(organizationIdClaim, out var organizationId))
        {
            var clone = principal.Clone();
            var identity = (ClaimsIdentity)clone.Identity!;

            var permissionsToRemove = identity.FindAll(c => c.Type is "permissions" or "permission_scope").ToList();
            foreach (var claim in permissionsToRemove)
                identity.RemoveClaim(claim);

            var permissions = await permissionCache.GetUserScopesAsync(organizationId, userId);

            foreach (var permission in permissions)
            {
                identity.AddClaim(new("permissions", permission.Key));
                identity.AddClaim(
                    new(
                        PermissionScopes.ClaimType,
                        JsonSerializer.Serialize(
                            new PermissionScopeClaim(
                                permission.Key,
                                permission.Value.IsGlobal,
                                permission.Value.AllowedBranchIds.ToArray(),
                                permission.Value.AllowedDepartmentIds.ToArray(),
                                permission.Value.AllowsDirectReportsOnly))));
            }

            identity.AddClaim(new("permissions_loaded", "true"));

            return clone;
        }

        return principal;
    }
}