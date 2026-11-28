using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.Shifts;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Shifts;

public class GetShiftsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetShifts_PaginationAndFiltering_Succeeds()
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var s1 = new Shift
        {
            OrganizationId = DefaultOrganizationId, Name = $"Night-{suffix}-A", StartTime = new(22, 0),
            EndTime = new(6, 0)
        };
        var s2 = new Shift
        {
            OrganizationId = DefaultOrganizationId, Name = $"Night-{suffix}-B", StartTime = new(23, 0),
            EndTime = new(7, 0)
        };
        var s3 = new Shift
        {
            OrganizationId = DefaultOrganizationId, Name = $"Day-{suffix}", StartTime = new(8, 0),
            EndTime = new(16, 0)
        };

        await ExecuteDbContextAsync(async db =>
        {
            await db.Shifts.AddRangeAsync(s1, s2, s3);
            await db.SaveChangesAsync();
        });

        var request = new GetShiftsRequest
        {
            Page = 1,
            PageSize = 10,
            Filter = $"Name =* Night-{suffix}"
        };

        var client = CreateClient();

        var (rsp, res) = await client.GETAsync<GetShiftsEndpoint, GetShiftsRequest, Paging<ShiftResponse>>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        rsp.Headers.ETag.ShouldBeNull();
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(2);
        res.Data.Any(s => s.Name == $"Night-{suffix}-A").ShouldBeTrue();
        res.Data.Any(s => s.Name == $"Night-{suffix}-B").ShouldBeTrue();
    }

    [Fact]
    public async Task GetShifts_IncludeDeleted_RespectsFlag()
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var activeShift = new Shift
        {
            OrganizationId = DefaultOrganizationId, Name = $"Active-{suffix}", StartTime = new(9, 0),
            EndTime = new(17, 0)
        };
        var deletedShift = new Shift
        {
            OrganizationId = DefaultOrganizationId, Name = $"Deleted-{suffix}", StartTime = new(9, 0),
            EndTime = new(17, 0), DeletedAt = DateTime.UtcNow
        };

        await ExecuteDbContextAsync(async db =>
        {
            await db.Shifts.AddRangeAsync(activeShift, deletedShift);
            await db.SaveChangesAsync();
        });

        var client = CreateClient();

        // Without IncludeDeleted
        var reqActiveOnly = new GetShiftsRequest { Filter = $"Name =* {suffix}", IncludeDeleted = false };
        var (rspActiveOnly, resActiveOnly) =
            await client.GETAsync<GetShiftsEndpoint, GetShiftsRequest, Paging<ShiftResponse>>(reqActiveOnly);

        rspActiveOnly.StatusCode.ShouldBe(HttpStatusCode.OK);
        resActiveOnly.ShouldNotBeNull();
        resActiveOnly.Data.Count().ShouldBe(1);
        resActiveOnly.Data.First().Name.ShouldBe($"Active-{suffix}");

        // With IncludeDeleted
        var reqAll = new GetShiftsRequest { Filter = $"Name =* {suffix}", IncludeDeleted = true };
        var (rspAll, resAll) =
            await client.GETAsync<GetShiftsEndpoint, GetShiftsRequest, Paging<ShiftResponse>>(reqAll);

        rspAll.StatusCode.ShouldBe(HttpStatusCode.OK);
        resAll.ShouldNotBeNull();
        resAll.Data.Count().ShouldBe(2);
        resAll.Data.Any(s => s.Name == $"Deleted-{suffix}").ShouldBeTrue();
    }
}