using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.Agent.Tools;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Agent.Tools;

public class DraftSalaryRevisionToolTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task ExecuteAsync_ShouldReturnWidget_WhenEmployeeExists()
    {
        // Arrange
        var targetEmployeeId = Guid.NewGuid();
        var targetUserId = Guid.NewGuid();

        using var scope = App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CurrentOrganizationId = DefaultOrganizationId;

        db.Users.Add(
            new()
            {
                OrganizationId = DefaultOrganizationId,
                Id = targetUserId, ClerkId = $"c_{targetUserId:N}", Email = $"target_{targetUserId:N}@test.com",
                FirstName = "Target", LastName = "Employee"
            });
        db.Employees.Add(
            new()
            {
                Id = targetEmployeeId, UserId = targetUserId, OrganizationId = DefaultOrganizationId,
                JoinedAt = DateOnly.FromDateTime(DateTime.UtcNow)
            });
        await db.SaveChangesAsync();

        var tool = new DraftSalaryRevisionTool(
            db,
            Mock.Of<ICurrentUserService>(u
                => u.GetScope(AppPermissions.PayrollManage) == new UserPermissionScope(true, new HashSet<Guid>())));
        var args = JsonSerializer.Serialize(
            new
            {
                targetEmployeeId = targetEmployeeId.ToString(),
                newCtc = 1200000.00,
                effectiveFrom = "2026-04-01"
            });

        // Act
        var result = await tool.ExecuteAsync(args, DefaultOrganizationId, DefaultEmployeeId, CancellationToken.None);

        // Assert
        result.IsWidget.ShouldBeTrue();

        var json = JsonSerializer.Serialize(result.WidgetData);
        json.ShouldContain($"\"{targetEmployeeId}\"");
        json.ShouldContain("\"employeeName\":\"Target Employee\"");
        json.ShouldContain("\"newCtc\":1200000");

        var audit = db.AuditLogs.Local.Single(a => a.ActionType == AuditActionType.AiToolExecution);
        audit.EntityId.ShouldBe(targetEmployeeId.ToString());
        audit.Changes.ShouldBe(args);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReturnError_WhenEmployeeDoesNotExist()
    {
        // Arrange
        using var scope = App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CurrentOrganizationId = DefaultOrganizationId;

        var tool = new DraftSalaryRevisionTool(
            db,
            Mock.Of<ICurrentUserService>(u
                => u.GetScope(AppPermissions.PayrollManage) == new UserPermissionScope(true, new HashSet<Guid>())));
        var args = JsonSerializer.Serialize(
            new
            {
                targetEmployeeId = Guid.NewGuid().ToString(),
                newCtc = 1200000.00,
                effectiveFrom = "2026-04-01"
            });

        // Act
        var result = await tool.ExecuteAsync(args, DefaultOrganizationId, DefaultEmployeeId, CancellationToken.None);

        // Assert
        result.IsWidget.ShouldBeFalse();
        result.LlmMessage.ShouldContain("Target employee not found");
    }
}