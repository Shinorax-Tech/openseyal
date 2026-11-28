using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Agent.Tools;
using Seyal.Features.Common.Services;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Agent.Tools;

public class GetUpcomingHolidaysToolTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task ExecuteAsync_ShouldReturnUpcomingHolidays_ForEmployeeBranch()
    {
        // Arrange
        using var scope = App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CurrentOrganizationId = DefaultOrganizationId;

        var timeProvider = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var timezoneService = scope.ServiceProvider.GetRequiredService<ITimezoneService>();

        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        db.PublicHolidays.Add(
            new()
            {
                OrganizationId = DefaultOrganizationId,
                Name = "Future Holiday 1",
                Date = today.AddDays(5),
                Type = PublicHolidayType.Mandatory
            });
        var otherBranch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Other", Code = "OTH" };
        db.Branches.Add(otherBranch);
        db.PublicHolidays.Add(
            new()
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId,
                Name = "Own Branch Holiday", Date = today.AddDays(6), Type = PublicHolidayType.Mandatory
            });
        db.PublicHolidays.Add(
            new()
            {
                OrganizationId = DefaultOrganizationId, BranchId = otherBranch.Id,
                Name = "Other Branch Holiday", Date = today.AddDays(7), Type = PublicHolidayType.Mandatory
            });
        db.PublicHolidays.Add(
            new()
            {
                OrganizationId = DefaultOrganizationId,
                Name = "Past Holiday",
                Date = today.AddDays(-5),
                Type = PublicHolidayType.Mandatory
            });
        await db.SaveChangesAsync();

        var tool = new GetUpcomingHolidaysTool(db, timezoneService, timeProvider);
        var args = JsonSerializer.Serialize(new { limit = 10 });

        // Act
        var result = await tool.ExecuteAsync(args, DefaultOrganizationId, DefaultEmployeeId, CancellationToken.None);

        // Assert
        result.IsWidget.ShouldBeFalse();
        result.LlmMessage.ShouldContain("Future Holiday 1");
        result.LlmMessage.ShouldNotContain("Past Holiday");
        result.LlmMessage.ShouldContain("Own Branch Holiday");
        result.LlmMessage.ShouldNotContain("Other Branch Holiday");
        JsonDocument.Parse(result.LlmMessage).RootElement.GetArrayLength().ShouldBe(2);
    }
}