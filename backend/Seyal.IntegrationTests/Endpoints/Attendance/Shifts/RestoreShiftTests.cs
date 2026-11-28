using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.Shifts;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Shifts;

public class RestoreShiftTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task RestoreShift_ValidSoftDeleted_Succeeds()
    {
        var shift = new Shift
        {
            OrganizationId = DefaultOrganizationId,
            Name = $"ToRestore-{Guid.NewGuid():N}",
            StartTime = new(9, 0),
            EndTime = new(17, 0),
            DeletedAt = DateTime.UtcNow
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.Shifts.Add(shift);
            await db.SaveChangesAsync();
        });

        var request = new RestoreShiftRequest { Id = shift.Id };
        var client = CreateIdempotentClient(shift.xmin.ToString());

        var (rsp, _) = await client.POSTAsync<RestoreShiftEndpoint, RestoreShiftRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var restored = await FindEntityAsync<Shift>(shift.Id);
        restored.ShouldNotBeNull();
        restored.DeletedAt.ShouldBeNull();
    }

    [Fact]
    public async Task RestoreShift_DuplicateActiveName_ReturnsConflict()
    {
        var clashingName = $"Clash-{Guid.NewGuid():N}";

        var deletedShift = new Shift
        {
            OrganizationId = DefaultOrganizationId,
            Name = clashingName,
            StartTime = new(9, 0),
            EndTime = new(17, 0),
            DeletedAt = DateTime.UtcNow
        };

        var activeShift = new Shift
        {
            OrganizationId = DefaultOrganizationId,
            Name = clashingName,
            StartTime = new(9, 0),
            EndTime = new(17, 0)
        };

        await ExecuteDbContextAsync(async db =>
        {
            await db.Shifts.AddRangeAsync(deletedShift, activeShift);
            await db.SaveChangesAsync();
        });

        var request = new RestoreShiftRequest { Id = deletedShift.Id };
        var client = CreateIdempotentClient(deletedShift.xmin.ToString());

        var (rsp, _) = await client.POSTAsync<RestoreShiftEndpoint, RestoreShiftRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Cannot restore because another active shift with this name already exists.");
    }
}