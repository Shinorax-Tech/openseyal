using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.PublicHolidays;
using Seyal.Features.Common;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.PublicHolidays;

public class UpdatePublicHolidayTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdatePublicHoliday_ValidRequest_Succeeds()
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var holiday = new PublicHoliday
        {
            OrganizationId = DefaultOrganizationId, Name = $"OldHoliday-{suffix}", Date = new(2026, 6, 1),
            Type = PublicHolidayType.Mandatory
        };

        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            db.PublicHolidays.Add(holiday);
            await db.SaveChangesAsync();

            var freshHoliday = await db.PublicHolidays.AsNoTracking().FirstAsync(h => h.Id == holiday.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshHoliday.xmin);
        });

        var request = new UpdatePublicHolidayRequest
        {
            Id = holiday.Id,
            IfMatch = ifMatch,
            Name = $"NewHoliday-{suffix}",
            Date = new(2026, 6, 2),
            Type = PublicHolidayType.Optional
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, response) =
            await client.PATCHAsync<UpdatePublicHolidayEndpoint, UpdatePublicHolidayRequest, PublicHolidayResponse>(
                request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.ShouldNotBeNull();
        response!.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();

        var updated = await FindEntityAsync<PublicHoliday>(holiday.Id);
        updated.ShouldNotBeNull();
        updated.Name.ShouldBe($"NewHoliday-{suffix}");
        updated.Date.ShouldBe(new(2026, 6, 2));
        updated.Type.ShouldBe(PublicHolidayType.Optional);
    }
}