using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Features.Announcements;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Announcements;

public class GetAnnouncementAudienceBranchesTests(SeyalAppFixture app) : AnnouncementTestBase(app)
{
    [Fact]
    public async Task GetAnnouncementAudienceBranches_BranchScope_OnlyReturnsAuthorizedChoices()
    {
        await DepartmentAsync();
        var second = await BranchAsync();
        await DepartmentAsync(second);
        var (http, page) = await Scoped(new(false, new HashSet<Guid> { DefaultBranchId }))
                               .GETAsync<GetAnnouncementAudienceBranchesEndpoint, AnnouncementQuery,
                                   Paging<AnnouncementAudienceChoiceResponse>>(new());
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        page.Count.ShouldBe(1);
        page.Data.Select(r => r.Id).ShouldBe([DefaultBranchId]);
    }
}