using System.Net;
using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.PublicHolidays;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.PublicHolidays;

public class CreatePublicHolidayTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task CreatePublicHoliday_ValidGlobalHoliday_Succeeds()
    {
        var request = new CreatePublicHolidayRequest
        {
            Name = "Christmas Day",
            Date = new(2026, 12, 25),
            Type = PublicHolidayType.Mandatory,
            BranchId = null
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<CreatePublicHolidayEndpoint, CreatePublicHolidayRequest, PublicHolidayResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag!.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        rsp.Headers.Location.ShouldNotBeNull();
        var (detailHttp, detail) =
            await client.GETAsync<GetPublicHolidayEndpoint, GetPublicHolidayRequest, PublicHolidayResponse>(
                new() { Id = res.Id });
        detailHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonSerializer.Serialize(res).ShouldBe(JsonSerializer.Serialize(detail));

        var holiday = await FindEntityAsync<PublicHoliday>(res.Id);
        holiday.ShouldNotBeNull();
        holiday.Name.ShouldBe("Christmas Day");
        holiday.BranchId.ShouldBeNull();
        holiday.Type.ShouldBe(PublicHolidayType.Mandatory);
    }

    [Fact]
    public async Task CreatePublicHoliday_DuplicateDateAndName_ReturnsConflict()
    {
        var date = new DateOnly(2026, 05, 01);
        var name = "Labor Day";

        await ExecuteDbContextAsync(async db =>
        {
            var exists = await db.PublicHolidays.AnyAsync(h => h.Date == date && h.Name == name && h.BranchId == null);

            if (!exists)
            {
                db.PublicHolidays.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, Name = name, Date = date,
                        Type = PublicHolidayType.Mandatory
                    });
                await db.SaveChangesAsync();
            }
        });

        var request = new CreatePublicHolidayRequest { Name = name, Date = date, Type = PublicHolidayType.Mandatory };
        var client = CreateIdempotentClient();

        var (rsp, _) =
            await client.POSTAsync<CreatePublicHolidayEndpoint, CreatePublicHolidayRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }
}