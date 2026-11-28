using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.IntegrationTests.Setup;

public class TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
                             ILoggerFactory logger,
                             UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var userId = Request.Headers["X-Test-UserId"].FirstOrDefault();
        var organizationId = Request.Headers["X-Test-OrganizationId"].FirstOrDefault();
        var employeeId = Request.Headers["X-Test-EmployeeId"].FirstOrDefault();
        var clerkId = Request.Headers["X-Test-ClerkId"].FirstOrDefault() ?? "test_clerk_user";
        var omitPermissions = Request.Headers["X-Test-OmitPermissions"].FirstOrDefault() == "true";
        var requestedPermissions = Request.Headers["X-Test-Permissions"].FirstOrDefault();

        var claims = new List<Claim>
        {
            new("sub", clerkId),
            new("seyal_user_id", string.IsNullOrEmpty(userId) || userId == "none" ? Guid.Empty.ToString() : userId),
            new("permissions_loaded", "true")
        };

        if (!string.IsNullOrEmpty(organizationId) && organizationId != "none")
        {
            claims.Add(new("organization_id", organizationId));

            if (!string.IsNullOrEmpty(employeeId) && employeeId != "none")
                claims.Add(new("employee_id", employeeId));
        }

        if (!omitPermissions)
        {
            IEnumerable<string> permissions = string.IsNullOrWhiteSpace(requestedPermissions)
                                                  ? AppPermissions.All
                                                  : requestedPermissions.Split(
                                                      ',',
                                                      StringSplitOptions.TrimEntries |
                                                      StringSplitOptions.RemoveEmptyEntries);
            claims.AddRange(permissions.Select(permission => new Claim("permissions", permission)));
            var scopesJson = Request.Headers["X-Test-PermissionScopes"].FirstOrDefault();
            var scopes = string.IsNullOrEmpty(scopesJson)
                             ? permissions.Select(p => new PermissionScopeClaim(p, true, [])).ToArray()
                             : JsonSerializer.Deserialize<PermissionScopeClaim[]>(scopesJson) ?? [];
            claims.AddRange(
                scopes.Select(scope => new Claim(PermissionScopes.ClaimType, JsonSerializer.Serialize(scope))));
        }

        var claimsIdentity = new ClaimsIdentity(claims, "Test");
        var principal = new ClaimsPrincipal(claimsIdentity);
        var ticket = new AuthenticationTicket(principal, "Test");

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}