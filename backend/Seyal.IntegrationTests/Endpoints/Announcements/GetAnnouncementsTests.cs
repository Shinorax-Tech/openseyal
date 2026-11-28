using System.Net;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Enums;
using Seyal.Features.Announcements;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Announcements;

public class GetAnnouncementsTests(SeyalAppFixture app) : AnnouncementTestBase(app)
{
    [Fact]
    public async Task GetAnnouncements_ScopeFiltersBeforePagination_ExcludesOtherAuthors()
    {
        var a = await SeedAsync(AnnouncementStatus.Draft, all: false, branches: [DefaultBranchId]);
        await SeedAsync(AnnouncementStatus.Draft, await EmployeeAsync(), false, branches: [DefaultBranchId]);
        await SeedAsync(AnnouncementStatus.Draft);
        var deleted = await SeedAsync(AnnouncementStatus.Draft, all: false, branches: [DefaultBranchId]);
        await ExecuteDbContextAsync(async db =>
        {
            db.Announcements.Remove(await db.Announcements.SingleAsync(x => x.Id == deleted.Id));
            await db.SaveChangesAsync();
        });
        var (http, page) = await Scoped(new(false, new HashSet<Guid> { DefaultBranchId }))
                               .GETAsync<GetAnnouncementsEndpoint, AnnouncementQuery, Paging<AnnouncementResponse>>(
                                   new() { PageSize = 1 });
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        page.Count.ShouldBe(1);
        page.Data.Select(r => r.Id).ShouldBe([a.Id]);
    }
}