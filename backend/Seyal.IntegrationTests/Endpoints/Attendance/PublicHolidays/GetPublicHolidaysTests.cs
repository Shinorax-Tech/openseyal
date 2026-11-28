using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.PublicHolidays;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.PublicHolidays;

public class GetPublicHolidaysTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetPublicHolidays_FiltersAndProjectsCorrectly()
    {
        var uniqueMarker = $"FilterHoliday_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            await db.PublicHolidays.AddRangeAsync(
                new PublicHoliday
                {
                    OrganizationId = DefaultOrganizationId, Name = $"{uniqueMarker}_A", Date = new(2026, 1, 1),
                    Type = PublicHolidayType.Mandatory
                },
                new PublicHoliday
                {
                    OrganizationId = DefaultOrganizationId, Name = $"{uniqueMarker}_B", Date = new(2026, 1, 2),
                    Type = PublicHolidayType.Optional
                });
            await db.SaveChangesAsync();
        });

        var request = new GetPublicHolidaysRequest
        {
            Filter = $"Name =* {uniqueMarker},Type=Optional"
        };

        var client = CreateClient();

        var (rsp, res) =
            await client
                .GETAsync<GetPublicHolidaysEndpoint, GetPublicHolidaysRequest, Paging<PublicHolidayResponse>>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);
        res.Data.First().Name.ShouldBe($"{uniqueMarker}_B");
        res.Data.First().Type.ShouldBe(PublicHolidayType.Optional);
    }
}