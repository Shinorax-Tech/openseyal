using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Features.Announcements;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Announcements;

public class GetAnnouncementAudienceDepartmentsTests(SeyalAppFixture app) : AnnouncementTestBase(app)
{
    [Fact]
    public async Task GetAnnouncementAudienceDepartments_BranchScope_OnlyReturnsAuthorizedChoices()
    {
        var department = await DepartmentAsync();
        var second = await BranchAsync();
        await DepartmentAsync(second);
        var (http, page) = await Scoped(new(false, new HashSet<Guid> { DefaultBranchId }))
                               .GETAsync<GetAnnouncementAudienceDepartmentsEndpoint, AnnouncementQuery,
                                   Paging<AnnouncementAudienceChoiceResponse>>(new());
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        page.Count.ShouldBe(1);
        page.Data.Select(r => r.Id).ShouldBe([department]);
    }
}