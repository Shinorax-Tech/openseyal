using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.PublicHolidays;
using Seyal.Features.Common;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.PublicHolidays;

public class BatchDeletePublicHolidayTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task BatchDeletePublicHoliday_ValidItems_SoftDeletes()
    {
        var h1 = new PublicHoliday
        {
            OrganizationId = DefaultOrganizationId, Name = "BatchDel1", Date = new(2026, 5, 1),
            Type = PublicHolidayType.Mandatory
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.PublicHolidays.Add(h1);
            await db.SaveChangesAsync();
        });

        var req = new BatchDeletePublicHolidayRequest
        {
            Items = [new() { Id = h1.Id, IfMatch = h1.xmin.ToString() }]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<BatchDeletePublicHolidayEndpoint, BatchDeletePublicHolidayRequest,
                    BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.Successful.Count.ShouldBe(1);

        // Verify standard queries filter the soft-deleted entity out
        var hidden = await FindEntityAsync<PublicHoliday>(h1.Id);
        hidden.ShouldBeNull();

        // Verify soft-deleted rows still exist on unfiltered state with DeletedAt populated
        var softDeleted = await FindEntityAsync<PublicHoliday>(h1.Id, true);
        softDeleted.ShouldNotBeNull();
        softDeleted.DeletedAt.ShouldNotBeNull();
    }
}