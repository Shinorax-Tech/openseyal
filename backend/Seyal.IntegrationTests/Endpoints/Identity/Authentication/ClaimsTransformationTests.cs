using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Identity.Authentication;

public class ClaimsTransformationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task TransformAsync_ResolvesUserContextAndPermissionsFromClerkId()
    {
        var testClerkId = $"clerk_{Guid.NewGuid():N}";
        var testOrganizationId = DefaultOrganizationId;
        var testUserId = Guid.NewGuid();

        using (var scope = App.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.CurrentOrganizationId = testOrganizationId;

            var user = new User
            {
                OrganizationId = testOrganizationId,
                Id = testUserId,
                ClerkId = testClerkId,
                Email = $"user_{testUserId:N}@test.com",
                FirstName = "Clerk",
                LastName = "User"
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();

            var adminRole = await db.Roles.SingleAsync(r => r.Name == AppRoles.Admin);
            db.UserRoles.Add(
                new()
                {
                    UserId = testUserId,
                    RoleId = adminRole.Id,
                    OrganizationId = testOrganizationId
                });

            await db.SaveChangesAsync();
        }

        using (var scope = App.Services.CreateScope())
        {
            var userContextService = scope.ServiceProvider.GetRequiredService<IUserContextService>();
            var permissionCache = scope.ServiceProvider.GetRequiredService<IPermissionCacheService>();

            var transformer = new PermissionClaimsTransformation(
                userContextService,
                permissionCache,
                scope.ServiceProvider.GetRequiredService<IEmployeeAssignmentService>());

            // Incoming principal with ONLY Clerk "sub" claim:
            var incomingIdentity = new ClaimsIdentity([new("sub", testClerkId)], "Bearer");
            var incomingPrincipal = new ClaimsPrincipal(incomingIdentity);

            var transformedPrincipal = await transformer.TransformAsync(incomingPrincipal);

            transformedPrincipal.ShouldNotBeNull();
            transformedPrincipal.FindFirst("seyal_user_id")?.Value.ShouldBe(testUserId.ToString());
            transformedPrincipal.FindFirst("organization_id")?.Value.ShouldBe(testOrganizationId.ToString());
            transformedPrincipal.FindFirst("permissions_loaded")?.Value.ShouldBe("true");

            // Verify permissions were dynamically loaded and attached
            var permissions = transformedPrincipal.FindAll("permissions").Select(c => c.Value).ToList();
            permissions.ShouldContain(AppPermissions.RolesManage);
            permissions.ShouldContain(AppPermissions.EmployeesManage);
        }
    }

    [Fact]
    public async Task TransformAsync_UnauthenticatedPrincipal_ReturnsUnchanged()
    {
        using var scope = App.Services.CreateScope();
        var userContextService = scope.ServiceProvider.GetRequiredService<IUserContextService>();
        var permissionCache = scope.ServiceProvider.GetRequiredService<IPermissionCacheService>();

        var transformer = new PermissionClaimsTransformation(
            userContextService,
            permissionCache,
            scope.ServiceProvider.GetRequiredService<IEmployeeAssignmentService>());

        var unauthenticatedPrincipal = new ClaimsPrincipal(new ClaimsIdentity());

        var result = await transformer.TransformAsync(unauthenticatedPrincipal);

        result.ShouldBeSameAs(unauthenticatedPrincipal);
        result.HasClaim(c => c.Type == "permissions_loaded").ShouldBeFalse();
    }

    [Fact]
    public async Task TransformAsync_AlreadyTransformed_ReturnsUnchanged()
    {
        using var scope = App.Services.CreateScope();
        var userContextService = scope.ServiceProvider.GetRequiredService<IUserContextService>();
        var permissionCache = scope.ServiceProvider.GetRequiredService<IPermissionCacheService>();

        var transformer = new PermissionClaimsTransformation(
            userContextService,
            permissionCache,
            scope.ServiceProvider.GetRequiredService<IEmployeeAssignmentService>());

        var identity = new ClaimsIdentity([new("permissions_loaded", "true")], "Bearer");
        var principal = new ClaimsPrincipal(identity);

        var result = await transformer.TransformAsync(principal);

        result.ShouldBeSameAs(principal);
    }

    [Fact]
    public async Task TransformAsync_OverwritesStaleTokenClaims_WithAuthoritativeDbValues()
    {
        var testClerkId = $"clerk_{Guid.NewGuid():N}";
        var testOrganizationId = DefaultOrganizationId;
        var actualUserId = Guid.NewGuid();
        var actualEmployeeId = Guid.NewGuid();

        var staleUserId = Guid.NewGuid();
        var staleOrganizationId = Guid.NewGuid();
        var staleEmployeeId = Guid.NewGuid();

        using (var scope = App.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.CurrentOrganizationId = testOrganizationId;

            var user = new User
            {
                OrganizationId = testOrganizationId,
                Id = actualUserId,
                ClerkId = testClerkId,
                Email = $"stale_test_{actualUserId:N}@test.com",
                FirstName = "Authoritative",
                LastName = "User"
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();

            var employee = new Employee
            {
                Id = actualEmployeeId,
                UserId = actualUserId,
                OrganizationId = testOrganizationId,
                JoinedAt = DateOnly.FromDateTime(DateTime.UtcNow),
                DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-30))
            };
            db.Employees.Add(employee);

            var adminRole = await db.Roles.SingleAsync(r => r.Name == AppRoles.Admin);
            db.UserRoles.Add(
                new()
                {
                    UserId = actualUserId,
                    RoleId = adminRole.Id,
                    OrganizationId = testOrganizationId
                });

            await db.SaveChangesAsync();
        }

        using (var scope = App.Services.CreateScope())
        {
            var userContextService = scope.ServiceProvider.GetRequiredService<IUserContextService>();
            var permissionCache = scope.ServiceProvider.GetRequiredService<IPermissionCacheService>();

            var transformer = new PermissionClaimsTransformation(
                userContextService,
                permissionCache,
                scope.ServiceProvider.GetRequiredService<IEmployeeAssignmentService>());

            // Incoming principal with STALE claims in JWT
            var incomingIdentity = new ClaimsIdentity(
                [
                    new("sub", testClerkId),
                    new("seyal_user_id", staleUserId.ToString()),
                    new("organization_id", staleOrganizationId.ToString()),
                    new("employee_id", staleEmployeeId.ToString())
                ],
                "Bearer");
            var incomingPrincipal = new ClaimsPrincipal(incomingIdentity);

            var transformedPrincipal = await transformer.TransformAsync(incomingPrincipal);

            transformedPrincipal.ShouldNotBeNull();

            // Authoritative DB values should overwrite stale values
            transformedPrincipal.FindAll("seyal_user_id").Select(c => c.Value).ShouldBe([actualUserId.ToString()]);
            transformedPrincipal.FindAll("organization_id").Select(c => c.Value)
                                .ShouldBe([testOrganizationId.ToString()]);
            transformedPrincipal.FindAll("employee_id").Select(c => c.Value).ShouldBe([actualEmployeeId.ToString()]);
            transformedPrincipal.FindFirst("permissions_loaded")?.Value.ShouldBe("true");

            var permissions = transformedPrincipal.FindAll("permissions").Select(c => c.Value).ToList();
            permissions.ShouldContain(AppPermissions.RolesManage);
        }
    }

    [Fact]
    public async Task TransformAsync_FallbackForIntegrationTestTokens_WithoutClerkId()
    {
        var testOrganizationId = DefaultOrganizationId;
        var testUserId = Guid.NewGuid();

        using (var scope = App.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.CurrentOrganizationId = testOrganizationId;

            var user = new User
            {
                OrganizationId = testOrganizationId,
                Id = testUserId,
                ClerkId = $"c_{testUserId:N}",
                Email = $"fallback_{testUserId:N}@test.com"
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();

            var adminRole = await db.Roles.SingleAsync(r => r.Name == AppRoles.Admin);
            db.UserRoles.Add(
                new()
                {
                    UserId = testUserId,
                    RoleId = adminRole.Id,
                    OrganizationId = testOrganizationId
                });

            await db.SaveChangesAsync();
        }

        using (var scope = App.Services.CreateScope())
        {
            var userContextService = scope.ServiceProvider.GetRequiredService<IUserContextService>();
            var permissionCache = scope.ServiceProvider.GetRequiredService<IPermissionCacheService>();

            var transformer = new PermissionClaimsTransformation(
                userContextService,
                permissionCache,
                scope.ServiceProvider.GetRequiredService<IEmployeeAssignmentService>());

            // Incoming principal with NO clerkId/sub claim, only seyal_user_id & organization_id
            var incomingIdentity = new ClaimsIdentity(
                [
                    new("seyal_user_id", testUserId.ToString()),
                    new("organization_id", testOrganizationId.ToString())
                ],
                "Bearer");
            var incomingPrincipal = new ClaimsPrincipal(incomingIdentity);

            var transformedPrincipal = await transformer.TransformAsync(incomingPrincipal);

            transformedPrincipal.ShouldNotBeNull();
            transformedPrincipal.FindFirst("seyal_user_id")?.Value.ShouldBe(testUserId.ToString());
            transformedPrincipal.FindFirst("organization_id")?.Value.ShouldBe(testOrganizationId.ToString());
            transformedPrincipal.FindFirst("permissions_loaded")?.Value.ShouldBe("true");

            var permissions = transformedPrincipal.FindAll("permissions").Select(c => c.Value).ToList();
            permissions.ShouldNotBeEmpty();
        }
    }

    [Fact]
    public async Task TransformAsync_StripsUntrustedIncomingPermissions_ClerkFlow()
    {
        var testClerkId = $"clerk_{Guid.NewGuid():N}";
        var testOrganizationId = DefaultOrganizationId;
        var testUserId = Guid.NewGuid();

        using (var scope = App.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.CurrentOrganizationId = testOrganizationId;

            var user = new User
            {
                OrganizationId = testOrganizationId,
                Id = testUserId,
                ClerkId = testClerkId,
                Email = $"untrusted_perm_{testUserId:N}@test.com",
                FirstName = "Untrusted",
                LastName = "User"
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();

            // Give user ONLY Employees_Read permission via a custom role
            var customRole = new Role
            {
                OrganizationId = testOrganizationId,
                Name = "Viewer",
                Permissions = [new() { PermissionName = AppPermissions.EmployeesRead }]
            };
            db.Roles.Add(customRole);

            db.UserRoles.Add(
                new()
                {
                    UserId = testUserId,
                    RoleId = customRole.Id,
                    OrganizationId = testOrganizationId
                });

            await db.SaveChangesAsync();
        }

        using (var scope = App.Services.CreateScope())
        {
            var userContextService = scope.ServiceProvider.GetRequiredService<IUserContextService>();
            var permissionCache = scope.ServiceProvider.GetRequiredService<IPermissionCacheService>();

            var transformer = new PermissionClaimsTransformation(
                userContextService,
                permissionCache,
                scope.ServiceProvider.GetRequiredService<IEmployeeAssignmentService>());

            // Incoming principal with malicious/untrusted permissions claim in token
            var incomingIdentity = new ClaimsIdentity(
                [
                    new("sub", testClerkId),
                    new("permissions", "Rogue_Super_Admin_Permission"),
                    new("permissions", AppPermissions.RolesManage)
                ],
                "Bearer");
            var incomingPrincipal = new ClaimsPrincipal(incomingIdentity);

            var transformedPrincipal = await transformer.TransformAsync(incomingPrincipal);

            transformedPrincipal.ShouldNotBeNull();
            var permissions = transformedPrincipal.FindAll("permissions").Select(c => c.Value).ToList();

            // Untrusted permissions must be stripped
            permissions.ShouldNotContain("Rogue_Super_Admin_Permission");
            permissions.ShouldNotContain(AppPermissions.RolesManage);

            // Only legitimate database permissions must be present
            permissions.ShouldContain(AppPermissions.EmployeesRead);
        }
    }

    [Fact]
    public async Task TransformAsync_StripsUntrustedIncomingPermissions_FallbackFlow()
    {
        var testOrganizationId = DefaultOrganizationId;
        var testUserId = Guid.NewGuid();

        using (var scope = App.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.CurrentOrganizationId = testOrganizationId;

            var user = new User
            {
                OrganizationId = testOrganizationId,
                Id = testUserId,
                ClerkId = $"c_{testUserId:N}",
                Email = $"fallback_untrusted_{testUserId:N}@test.com",
                FirstName = "Fallback",
                LastName = "User"
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();

            var customRole = new Role
            {
                OrganizationId = testOrganizationId,
                Name = "Viewer",
                Permissions = [new() { PermissionName = AppPermissions.EmployeesRead }]
            };
            db.Roles.Add(customRole);

            db.UserRoles.Add(
                new()
                {
                    UserId = testUserId,
                    RoleId = customRole.Id,
                    OrganizationId = testOrganizationId
                });

            await db.SaveChangesAsync();
        }

        using (var scope = App.Services.CreateScope())
        {
            var userContextService = scope.ServiceProvider.GetRequiredService<IUserContextService>();
            var permissionCache = scope.ServiceProvider.GetRequiredService<IPermissionCacheService>();

            var transformer = new PermissionClaimsTransformation(
                userContextService,
                permissionCache,
                scope.ServiceProvider.GetRequiredService<IEmployeeAssignmentService>());

            // Incoming principal with untrusted permissions claim in fallback token
            var incomingIdentity = new ClaimsIdentity(
                [
                    new("seyal_user_id", testUserId.ToString()),
                    new("organization_id", testOrganizationId.ToString()),
                    new("permissions", "Rogue_Super_Admin_Permission")
                ],
                "Bearer");
            var incomingPrincipal = new ClaimsPrincipal(incomingIdentity);

            var transformedPrincipal = await transformer.TransformAsync(incomingPrincipal);

            transformedPrincipal.ShouldNotBeNull();
            var permissions = transformedPrincipal.FindAll("permissions").Select(c => c.Value).ToList();

            permissions.ShouldNotContain("Rogue_Super_Admin_Permission");
            permissions.ShouldContain(AppPermissions.EmployeesRead);
        }
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task TransformAsync_PreservesDepartmentAndDirectReportScopes(bool clerkFlow)
    {
        var department = Guid.NewGuid();
        var contexts = new Mock<IUserContextService>();
        contexts.Setup(c => c.GetUserContextAsync("scope-user", default))
                .ReturnsAsync(new UserContext(DefaultUserId, DefaultOrganizationId, DefaultEmployeeId));
        var cache = new Mock<IPermissionCacheService>();
        cache.Setup(c => c.GetUserScopesAsync(DefaultOrganizationId, DefaultUserId, default))
             .ReturnsAsync(
                 new Dictionary<string, UserPermissionScope>
                 {
                     [AppPermissions.EmployeesRead] = new(
                         false,
                         new HashSet<Guid>(),
                         new HashSet<Guid> { department },
                         true)
                 });
        var assignments = new Mock<IEmployeeAssignmentService>();
        assignments.Setup(a => a.TodayAsync(DefaultOrganizationId, default)).ReturnsAsync(new DateOnly(2026, 10, 17));
        var claims = new List<Claim>
        {
            new("seyal_user_id", DefaultUserId.ToString()), new("organization_id", DefaultOrganizationId.ToString())
        };
        if (clerkFlow)
            claims.Add(new("sub", "scope-user"));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        var transformed = await new PermissionClaimsTransformation(contexts.Object, cache.Object, assignments.Object)
                              .TransformAsync(principal);
        var scope = PermissionScopes.ReadAll(transformed)[AppPermissions.EmployeesRead];
        scope.IsGlobal.ShouldBeFalse();
        scope.AllowedBranchIds.ShouldBeEmpty();
        scope.AllowedDepartmentIds.ShouldBe([department]);
        scope.AllowsDirectReportsOnly.ShouldBeTrue();
    }
}