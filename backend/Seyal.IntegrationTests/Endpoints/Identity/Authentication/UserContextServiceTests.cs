using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Identity.Authentication;

public class UserContextServiceTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetUserContextAsync_CachedEmployeeMembershipChange_UsesDatabaseIdentity()
    {
        var clerkId = $"clerk_{Guid.NewGuid():N}";
        var userId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        await ExecuteDbContextAsync(async db =>
        {
            db.Users.Add(
                new()
                {
                    Id = userId, ClerkId = clerkId,
                    Email = $"membership_{userId:N}@test.com", OrganizationId = DefaultOrganizationId
                });
            db.Employees.Add(
                new()
                {
                    Id = employeeId,
                    UserId = userId,
                    OrganizationId = DefaultOrganizationId,
                    Status = EmployeeStatus.Active,
                    JoinedAt = DateOnly.FromDateTime(DateTime.UtcNow),
                    DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-25)),
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId,
                            EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow),
                            BranchId = DefaultBranchId
                        }
                    ]
                });
            await db.SaveChangesAsync();
        });

        using var scope = App.Services.CreateScope();
        var cache = scope.ServiceProvider.GetRequiredService<IDistributedCache>();
        var service = scope.ServiceProvider.GetRequiredService<IUserContextService>();
        var key = $"user:context:{clerkId}";
        await cache.SetStringAsync(
            key,
            JsonSerializer.Serialize(new UserContext(userId, DefaultOrganizationId, employeeId)));

        await ExecuteDbContextAsync(async db =>
        {
            var employee = await db.Employees.SingleAsync(e => e.Id == employeeId);
            employee.DeletedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        });

        var context = await service.GetUserContextAsync(clerkId);
        context.ShouldNotBeNull();
        context.EmployeeId.ShouldBeNull();
        JsonSerializer.Deserialize<UserContext>((await cache.GetStringAsync(key))!).EmployeeId.ShouldBeNull();
    }

    [Fact]
    public async Task GetUserContextAsync_ActiveEmployee_ReturnsValidEmployeeId()
    {
        var testClerkId = $"clerk_{Guid.NewGuid():N}";
        var userId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                Id = userId,
                ClerkId = testClerkId,
                Email = $"active_emp_{userId:N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            var employee = new Employee
            {
                Id = employeeId,
                UserId = userId,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                JoinedAt = DateOnly.FromDateTime(DateTime.UtcNow),
                DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-25)),
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow),
                        BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(employee);

            await db.SaveChangesAsync();
        });

        using var scope = App.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserContextService>();

        var context = await service.GetUserContextAsync(testClerkId);

        context.ShouldNotBeNull();
        context.UserId.ShouldBe(userId);
        context.OrganizationId.ShouldBe(DefaultOrganizationId);
        context.EmployeeId.ShouldBe(employeeId);
    }

    [Fact]
    public async Task GetUserContextAsync_SoftDeletedEmployee_ReturnsNullEmployeeId()
    {
        var testClerkId = $"clerk_{Guid.NewGuid():N}";
        var userId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                Id = userId,
                ClerkId = testClerkId,
                Email = $"deleted_emp_{userId:N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            var employee = new Employee
            {
                Id = employeeId,
                UserId = userId,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                JoinedAt = DateOnly.FromDateTime(DateTime.UtcNow),
                DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-25)),
                DeletedAt = DateTime.UtcNow,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow),
                        BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(employee);

            await db.SaveChangesAsync();
        });

        using var scope = App.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserContextService>();

        var context = await service.GetUserContextAsync(testClerkId);

        context.ShouldNotBeNull();
        context.UserId.ShouldBe(userId);
        context.OrganizationId.ShouldBe(DefaultOrganizationId);
        context.EmployeeId.ShouldBeNull();
    }

    [Fact]
    public async Task GetUserContextAsync_CorruptedCacheEntry_RemovesKeyAndFallsBackToDb()
    {
        var testClerkId = $"clerk_{Guid.NewGuid():N}";
        var userId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                Id = userId,
                ClerkId = testClerkId,
                Email = $"corrupt_cache_{userId:N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            await db.SaveChangesAsync();
        });

        using var scope = App.Services.CreateScope();
        var cache = scope.ServiceProvider.GetRequiredService<IDistributedCache>();
        var service = scope.ServiceProvider.GetRequiredService<IUserContextService>();

        var cacheKey = $"user:context:{testClerkId}";
        await cache.SetStringAsync(cacheKey, "INVALID_JSON_{{NOT_A_RECORD");

        // Act: should catch exception, remove bad cache key, query DB, and return valid context
        var context = await service.GetUserContextAsync(testClerkId);

        context.ShouldNotBeNull();
        context.UserId.ShouldBe(userId);
        context.OrganizationId.ShouldBe(DefaultOrganizationId);

        // Verify corrupted cache key was removed / replaced with valid serialized context
        var cachedVal = await cache.GetStringAsync(cacheKey);
        cachedVal.ShouldNotBe("INVALID_JSON_{{NOT_A_RECORD");
        cachedVal.ShouldNotBeNullOrEmpty();
    }
}