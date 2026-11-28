using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.PublicHolidays;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.PublicHolidays;

public class GetPublicHolidayTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetPublicHoliday_ValidId_ReturnsProjectedData()
    {
        var holiday = new PublicHoliday
        {
            OrganizationId = DefaultOrganizationId,
            Name = "New Year's Day",
            Date = new(2026, 1, 1),
            Type = PublicHolidayType.Mandatory
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.PublicHolidays.Add(holiday);
            await db.SaveChangesAsync();
        });

        var request = new GetPublicHolidayRequest { Id = holiday.Id };
        var client = CreateClient();

        var (rsp, res) =
            await client.GETAsync<GetPublicHolidayEndpoint, GetPublicHolidayRequest, PublicHolidayResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        rsp.Headers.ETag.ShouldNotBeNull();
        rsp.Headers.ETag.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        res.Id.ShouldBe(holiday.Id);
        res.Name.ShouldBe("New Year's Day");
        res.Type.ShouldBe(PublicHolidayType.Mandatory);
        res.ConcurrencyToken.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task GetPublicHoliday_NonExistentId_ReturnsNotFound()
    {
        var request = new GetPublicHolidayRequest { Id = Guid.NewGuid() };
        var client = CreateClient();

        var (rsp, _) =
            await client.GETAsync<GetPublicHolidayEndpoint, GetPublicHolidayRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        rsp.Headers.ETag.ShouldBeNull();
    }
}