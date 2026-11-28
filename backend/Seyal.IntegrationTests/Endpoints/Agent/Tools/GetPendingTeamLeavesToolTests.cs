using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Agent.Tools;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Agent.Tools;

public class GetPendingTeamLeavesToolTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task ExecuteAsync_ShouldReturnWidgetWithTeamLeaves_WhenTheyExist()
    {
        // Arrange
        using var scope = App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CurrentOrganizationId = DefaultOrganizationId;

        var subUserId = Guid.NewGuid();
        var subEmployeeId = Guid.NewGuid();
        db.Users.Add(
            new()
            {
                OrganizationId = DefaultOrganizationId,
                Id = subUserId, ClerkId = $"c_{subUserId:N}", Email = "sub@test.com", FirstName = "Sub",
                LastName = "User"
            });
        db.Employees.Add(
            new()
            {
                Id = subEmployeeId,
                UserId = subUserId,
                OrganizationId = DefaultOrganizationId,
                Supervisors = [new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId }],
                JoinedAt = DateOnly.FromDateTime(DateTime.UtcNow),
                EmployeeCode = "SUB-0099",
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

        db.LeaveRequests.Add(
            new()
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = subEmployeeId,
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow),
                Type = LeaveType.Casual,
                Status = RequestStatus.Pending,
                TotalDays = 1,
                Reason = "Personal work"
            });
        await db.SaveChangesAsync();

        var tool = new GetPendingTeamLeavesTool(db);
        var args = JsonSerializer.Serialize(new { limit = 5 });

        // Act
        var result = await tool.ExecuteAsync(args, DefaultOrganizationId, DefaultEmployeeId, CancellationToken.None);

        // Assert
        result.IsWidget.ShouldBeTrue();
        var json = JsonSerializer.Serialize(result.WidgetData);
        json.ShouldContain("Personal work");
        json.ShouldContain("Sub User");
        json.ShouldContain("SUB-0099");
    }
}