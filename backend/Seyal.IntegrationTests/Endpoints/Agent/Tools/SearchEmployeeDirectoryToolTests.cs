using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Agent.Tools;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Agent.Tools;

public class SearchEmployeeDirectoryToolTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task ExecuteAsync_ShouldReturnWidgetWithResults_WhenEmployeeMatches()
    {
        // Arrange
        using var scope = App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CurrentOrganizationId = DefaultOrganizationId;

        var targetUserId = Guid.NewGuid();
        db.Users.Add(
            new()
            {
                OrganizationId = DefaultOrganizationId,
                Id = targetUserId, ClerkId = $"c_{targetUserId:N}", Email = "bob@test.com", FirstName = "Bob",
                LastName = "Smith"
            });
        db.Employees.Add(
            new()
            {
                Id = Guid.NewGuid(),
                UserId = targetUserId,
                OrganizationId = DefaultOrganizationId,
                EmployeeCode = "EMP-BOB-01",
                JoinedAt = DateOnly.FromDateTime(DateTime.UtcNow),
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow),
                        BranchId = DefaultBranchId
                    }
                ]
            });
        await db.SaveChangesAsync();

        var permissionCache = new Mock<IPermissionCacheService>();
        permissionCache
            .Setup(p => p.GetUserScopesAsync(DefaultOrganizationId, DefaultUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new Dictionary<string, UserPermissionScope>
                    { [AppPermissions.EmployeesRead] = new(true, new HashSet<Guid>()) });
        var tool = new SearchEmployeeDirectoryTool(db, permissionCache.Object);
        var args = JsonSerializer.Serialize(new { searchQuery = "Bob" });

        // Act
        var result = await tool.ExecuteAsync(args, DefaultOrganizationId, DefaultEmployeeId, CancellationToken.None);

        // Assert
        result.IsWidget.ShouldBeTrue();
        var json = JsonSerializer.Serialize(result.WidgetData);
        json.ShouldContain("Bob Smith");
        json.ShouldContain("EMP-BOB-01");
        permissionCache.Verify(
            p => p.GetUserScopesAsync(DefaultOrganizationId, DefaultUserId, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldFindEmployee_WhenSearchingByEmployeeCode()
    {
        // Arrange
        using var scope = App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CurrentOrganizationId = DefaultOrganizationId;

        var targetUserId = Guid.NewGuid();
        db.Users.Add(
            new()
            {
                OrganizationId = DefaultOrganizationId,
                Id = targetUserId, ClerkId = $"c_{targetUserId:N}", Email = "alice@test.com", FirstName = "Alice",
                LastName = "Brown"
            });
        db.Employees.Add(
            new()
            {
                Id = Guid.NewGuid(),
                UserId = targetUserId,
                OrganizationId = DefaultOrganizationId,
                EmployeeCode = "HQ-8899",
                JoinedAt = DateOnly.FromDateTime(DateTime.UtcNow),
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow),
                        BranchId = DefaultBranchId
                    }
                ]
            });
        await db.SaveChangesAsync();

        var permissionCache = new Mock<IPermissionCacheService>();
        permissionCache
            .Setup(p => p.GetUserScopesAsync(DefaultOrganizationId, DefaultUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new Dictionary<string, UserPermissionScope>
                    { [AppPermissions.EmployeesRead] = new(true, new HashSet<Guid>()) });
        var tool = new SearchEmployeeDirectoryTool(db, permissionCache.Object);
        var args = JsonSerializer.Serialize(new { searchQuery = "hq-88" }); // Case-insensitive partial match

        // Act
        var result = await tool.ExecuteAsync(args, DefaultOrganizationId, DefaultEmployeeId, CancellationToken.None);

        // Assert
        result.IsWidget.ShouldBeTrue();
        var json = JsonSerializer.Serialize(result.WidgetData);
        json.ShouldContain("Alice Brown");
        json.ShouldContain("HQ-8899");
    }
}