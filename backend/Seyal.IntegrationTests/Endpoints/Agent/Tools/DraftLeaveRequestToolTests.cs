using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Services;
using Seyal.Features.Agent.Tools;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Agent.Tools;

public class DraftLeaveRequestToolTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task ExecuteAsync_ShouldReturnWidget_WhenLeaveCostIsValid()
    {
        using var scope = App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CurrentOrganizationId = DefaultOrganizationId;

        var engine = scope.ServiceProvider.GetRequiredService<ILeaveCalculationEngine>();

        // Safely create and attach the profile to satisfy foreign keys
        var profile = new WorkWeekProfile { OrganizationId = DefaultOrganizationId, Name = "Standard" };
        db.WorkWeekProfiles.Add(profile);
        await db.SaveChangesAsync();

        var employee = await db.Employees.Include(e => e.Assignments).SingleAsync(e => e.Id == DefaultEmployeeId);
        employee!.Assignments.Single().WorkWeekProfileId = profile.Id;
        await db.SaveChangesAsync();

        var tool = new DraftLeaveRequestTool(db, engine);

        var nextMonday = DateTime.UtcNow.Date;
        while (nextMonday.DayOfWeek != DayOfWeek.Monday)
            nextMonday = nextMonday.AddDays(1);

        var args = JsonSerializer.Serialize(
            new
            {
                startDate = nextMonday.ToString("yyyy-MM-dd"),
                endDate = nextMonday.ToString("yyyy-MM-dd"),
                leaveType = "Sick",
                isHalfDay = false,
                reason = "Fever"
            });

        var result = await tool.ExecuteAsync(args, DefaultOrganizationId, DefaultEmployeeId, CancellationToken.None);

        result.IsWidget.ShouldBeTrue();

        var options = new JsonSerializerOptions { Converters = { new JsonStringEnumConverter() } };
        var json = JsonSerializer.Serialize(result.WidgetData, options);

        json.ShouldContain("\"systemCalculatedDays\":1");
        json.ShouldContain("\"Sick\"");
    }
}