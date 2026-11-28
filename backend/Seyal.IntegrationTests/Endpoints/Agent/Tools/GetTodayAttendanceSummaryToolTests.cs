using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Seyal.Data;
using Seyal.Features.Agent.Tools;
using Seyal.Features.Common.Services;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Agent.Tools;

public class GetTodayAttendanceSummaryToolTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task ExecuteAsync_ShouldReturnActiveStatus_WhenClockedIn()
    {
        // Arrange
        using var scope = App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CurrentOrganizationId = DefaultOrganizationId;

        var timeProvider = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var timezoneService = scope.ServiceProvider.GetRequiredService<ITimezoneService>();

        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        db.AttendanceSessions.Add(
            new()
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                Date = today,
                CheckIn = timeProvider.GetUtcNow().UtcDateTime.AddHours(-1)
            });
        await db.SaveChangesAsync();

        var tool = new GetTodayAttendanceSummaryTool(db, timezoneService, timeProvider);
        var args = JsonSerializer.Serialize(new { });

        // Act
        var result = await tool.ExecuteAsync(args, DefaultOrganizationId, DefaultEmployeeId, CancellationToken.None);

        // Assert
        result.IsWidget.ShouldBeTrue();
        result.LlmMessage.ShouldContain("Active");
    }
}