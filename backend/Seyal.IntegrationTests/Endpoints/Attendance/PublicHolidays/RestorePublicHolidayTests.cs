using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.PublicHolidays;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.PublicHolidays;

public class RestorePublicHolidayTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task RestorePublicHoliday_ValidSoftDeleted_Succeeds()
    {
        var holiday = new PublicHoliday
        {
            OrganizationId = DefaultOrganizationId, Name = $"ToRestore-{Guid.NewGuid():N}", Date = new(2026, 10, 1),
            Type = PublicHolidayType.Mandatory, DeletedAt = DateTime.UtcNow
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.PublicHolidays.Add(holiday);
            await db.SaveChangesAsync();
        });

        var request = new RestorePublicHolidayRequest { Id = holiday.Id };
        var client = CreateIdempotentClient(holiday.xmin.ToString());

        var (rsp, _) =
            await client.POSTAsync<RestorePublicHolidayEndpoint, RestorePublicHolidayRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var restored = await FindEntityAsync<PublicHoliday>(holiday.Id);
        restored.ShouldNotBeNull();
        restored.DeletedAt.ShouldBeNull();
    }
}