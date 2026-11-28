using Seyal.Domain.Constants;

namespace Seyal.Infrastructure.Authentication;

/// <summary>Transport permission policies. Resource scope is checked by handlers and services.</summary>
public static class EndpointAccess
{
    extension(EndpointDefinition endpoint)
    {
        public void AnyPermission(params string[] permissions)
        {
            ValidatePermissions(permissions);
            endpoint.Policy(policy => policy.RequireAuthenticatedUser().RequireAssertion(context =>
                permissions.Any(p => context.User.HasClaim("permissions", p))));
        }

        public void RequirePermission(params string[] permissions)
        {
            ValidatePermissions(permissions);
            endpoint.Policies(permissions);
        }

        public void RequirePermission(string permission, bool global)
        {
            ValidatePermissions([permission]);
            endpoint.Policies(permission);

            if (global)
            {
                endpoint.Policy(policy => policy.RequireAuthenticatedUser().RequireAssertion(context =>
                    PermissionScopes.Read(context.User, permission).IsGlobal));
            }
        }
    }

    private static void ValidatePermissions(string[] permissions)
    {
        if (permissions.Length == 0 || permissions.Any(p => !AppPermissions.All.Contains(p)))
            throw new InvalidOperationException("Unknown endpoint permission.");
    }
}