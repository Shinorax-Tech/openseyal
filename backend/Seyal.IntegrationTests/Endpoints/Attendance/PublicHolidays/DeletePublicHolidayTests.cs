using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.PublicHolidays;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.PublicHolidays;

public class DeletePublicHolidayTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeletePublicHoliday_ValidId_SoftDeletesSuccessfully()
    {
        var holiday = new PublicHoliday
        {
            OrganizationId = DefaultOrganizationId, Name = $"ToSoftDelete-{Guid.NewGuid():N}", Date = new(2026, 9, 1),
            Type = PublicHolidayType.Mandatory
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.PublicHolidays.Add(holiday);
            await db.SaveChangesAsync();
        });

        var request = new DeletePublicHolidayRequest { Id = holiday.Id };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<PublicHoliday>(holiday.Id));

        var (rsp, _) =
            await client.DELETEAsync<DeletePublicHolidayEndpoint, DeletePublicHolidayRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Verify standard queries filter the soft-deleted entity out
        var hidden = await FindEntityAsync<PublicHoliday>(holiday.Id);
        hidden.ShouldBeNull();

        // Verify soft-deleted rows still exist on unfiltered state with DeletedAt populated
        var softDeleted = await FindEntityAsync<PublicHoliday>(holiday.Id, true);
        softDeleted.ShouldNotBeNull();
        softDeleted.DeletedAt.ShouldNotBeNull();
    }
}