using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Identity.Authentication;

public class PermissionCacheServiceTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetUserPermissionsAsync_ReturnsPermissions_AndCachesWithCanonicalKey()
    {
        var userId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                Id = userId, OrganizationId = DefaultOrganizationId,
                ClerkId = $"c_{userId:N}",
                Email = $"perm_{userId:N}@test.com"
            };
            db.Users.Add(user);

            var adminRole =
                await db.Roles.FirstAsync(r => r.OrganizationId == DefaultOrganizationId && r.Name == AppRoles.Admin);
            db.UserRoles.Add(
                new()
                {
                    UserId = userId,
                    RoleId = adminRole.Id,
                    OrganizationId = DefaultOrganizationId
                });

            await db.SaveChangesAsync();
        });

        using var scope = App.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IPermissionCacheService>();
        var cache = scope.ServiceProvider.GetRequiredService<IDistributedCache>();

        var permissions = await service.GetUserPermissionsAsync(DefaultOrganizationId, userId);

        permissions.ShouldNotBeEmpty();
        permissions.ShouldContain(AppPermissions.RolesManage);

        // Verify the versioned scope key and global grant payload.
        var revision = await RevisionAsync(userId);
        var canonicalKey =
            $"permission-scopes:v1:organization:{DefaultOrganizationId}:revision:0:user:{userId}:revision:{revision}";
        var cachedString = await cache.GetStringAsync(canonicalKey);
        cachedString.ShouldNotBeNullOrEmpty();

        var cachedPermissions = JsonSerializer.Deserialize<PermissionScopeClaim[]>(cachedString);
        cachedPermissions.ShouldNotBeNull();
        cachedPermissions.ShouldContain(p => p.Permission == AppPermissions.RolesManage && p.IsGlobal);
    }

    [Fact]
    public async Task GetUserPermissionsAsync_DoesNotMutateDbContextCurrentOrganizationId()
    {
        var userId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                Id = userId, OrganizationId = DefaultOrganizationId,
                ClerkId = $"c_{userId:N}",
                Email = $"organization_mut_{userId:N}@test.com"
            };
            db.Users.Add(user);

            var adminRole =
                await db.Roles.FirstAsync(r => r.OrganizationId == DefaultOrganizationId && r.Name == AppRoles.Admin);
            db.UserRoles.Add(
                new()
                {
                    UserId = userId,
                    RoleId = adminRole.Id,
                    OrganizationId = DefaultOrganizationId
                });

            await db.SaveChangesAsync();
        });

        using var scope = App.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IPermissionCacheService>();

        // Ensure CurrentOrganizationId is initially null in this unauthenticated scope
        dbContext.CurrentOrganizationId.ShouldBeNull();

        await service.GetUserPermissionsAsync(DefaultOrganizationId, userId);

        // DbContext.CurrentOrganizationId should still be null — never mutated by cache service!
        dbContext.CurrentOrganizationId.ShouldBeNull();
    }

    [Fact]
    public async Task GetUserPermissionsAsync_ExcludesSoftDeletedRoles()
    {
        var userId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                Id = userId, OrganizationId = DefaultOrganizationId,
                ClerkId = $"c_{userId:N}",
                Email = $"soft_role_{userId:N}@test.com"
            };
            db.Users.Add(user);

            var deletedRole = new Role
            {
                OrganizationId = DefaultOrganizationId,
                Name = $"DeletedRole_{Guid.NewGuid():N}",
                DeletedAt = DateTime.UtcNow,
                Permissions =
                [
                    new() { PermissionName = "Special_Permission_To_Ignore" }
                ]
            };
            db.Roles.Add(deletedRole);

            db.UserRoles.Add(
                new()
                {
                    UserId = userId,
                    RoleId = deletedRole.Id,
                    OrganizationId = DefaultOrganizationId
                });

            await db.SaveChangesAsync();
        });

        using var scope = App.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IPermissionCacheService>();

        var permissions = await service.GetUserPermissionsAsync(DefaultOrganizationId, userId);

        // Permissions from soft-deleted role must not be included
        permissions.ShouldNotContain("Special_Permission_To_Ignore");
    }

    [Fact]
    public async Task InvalidateUserPermissionsAsync_AdvancesRevisionAndDoesNotReuseOldScopes()
    {
        var organizationId = DefaultOrganizationId;
        var userId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            db.Users.Add(
                new()
                {
                    Id = userId, OrganizationId = organizationId, ClerkId = Guid.NewGuid().ToString(),
                    Email = $"{Guid.NewGuid()}@test.com"
                });
            await db.SaveChangesAsync();
        });

        using var scope = App.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IPermissionCacheService>();
        var cache = scope.ServiceProvider.GetRequiredService<IDistributedCache>();

        var revision = await RevisionAsync(userId);
        var canonicalKey =
            $"permission-scopes:v1:organization:{organizationId}:revision:0:user:{userId}:revision:{revision}";
        await cache.SetStringAsync(canonicalKey, "[\"Dummy_Permission\"]");

        await service.InvalidateUserPermissionsAsync(organizationId, userId);

        (await RevisionAsync(userId)).ShouldBe(revision + 1);
        (await service.GetUserScopesAsync(organizationId, userId)).ShouldBeEmpty();
        var nextKey =
            $"permission-scopes:v1:organization:{organizationId}:revision:0:user:{userId}:revision:{revision + 1}";
        var cachedVal = await cache.GetStringAsync(nextKey);
        JsonSerializer.Deserialize<PermissionScopeClaim[]>(cachedVal!)!.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetUserPermissionsAsync_CorruptedCacheEntry_RemovesKeyAndFallsBackToDb()
    {
        var userId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                Id = userId, OrganizationId = DefaultOrganizationId,
                ClerkId = $"c_{userId:N}",
                Email = $"corrupt_perm_{userId:N}@test.com"
            };
            db.Users.Add(user);

            var adminRole =
                await db.Roles.FirstAsync(r => r.OrganizationId == DefaultOrganizationId && r.Name == AppRoles.Admin);
            db.UserRoles.Add(
                new()
                {
                    UserId = userId,
                    RoleId = adminRole.Id,
                    OrganizationId = DefaultOrganizationId
                });

            await db.SaveChangesAsync();
        });

        using var scope = App.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IPermissionCacheService>();
        var cache = scope.ServiceProvider.GetRequiredService<IDistributedCache>();

        var revision = await RevisionAsync(userId);
        var canonicalKey =
            $"permission-scopes:v1:organization:{DefaultOrganizationId}:revision:0:user:{userId}:revision:{revision}";
        await cache.SetStringAsync(canonicalKey, "INVALID_JSON_PERMISSION_{{CORRUPTED");

        var permissions = await service.GetUserPermissionsAsync(DefaultOrganizationId, userId);

        permissions.ShouldNotBeEmpty();
        permissions.ShouldContain(AppPermissions.RolesManage);

        // Corrupted cache should be replaced with valid serialized JSON
        var cachedVal = await cache.GetStringAsync(canonicalKey);
        cachedVal.ShouldNotBe("INVALID_JSON_PERMISSION_{{CORRUPTED");
        cachedVal.ShouldNotBeNullOrEmpty();
    }

    [Theory, InlineData("Employees_Manage"), InlineData("unknown.manage")]
    public async Task GetUserPermissionsAsync_NonCanonicalCachedGrant_FallsBackToDatabase(string permission)
    {
        using var scope = App.Services.CreateScope();
        var cache = scope.ServiceProvider.GetRequiredService<IDistributedCache>();
        var service = scope.ServiceProvider.GetRequiredService<IPermissionCacheService>();
        var revision = await RevisionAsync(DefaultUserId);
        var key =
            $"permission-scopes:v1:organization:{DefaultOrganizationId}:revision:0:user:{DefaultUserId}:revision:{revision}";
        await cache.SetStringAsync(
            key,
            JsonSerializer.Serialize(new[] { new PermissionScopeClaim(permission, true, []) }));
        var permissions = await service.GetUserPermissionsAsync(DefaultOrganizationId, DefaultUserId);
        permissions.ShouldNotContain(permission);
        permissions.ShouldContain(AppPermissions.EmployeesManage);
    }

    private Task<long> RevisionAsync(Guid userId)
        => ExecuteDbContextAsync(db => db.Users.AsNoTracking().Where(c => c.Id == userId)
                                         .Select(c => c.AuthorizationRevision).SingleAsync());
}