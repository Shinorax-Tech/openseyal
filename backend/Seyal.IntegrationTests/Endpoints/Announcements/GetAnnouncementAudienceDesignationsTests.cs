using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Features.Announcements;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Announcements;

public class GetAnnouncementAudienceDesignationsTests(SeyalAppFixture app) : AnnouncementTestBase(app)
{
    [Fact]
    public async Task GetAnnouncementAudienceDesignations_DepartmentScope_ReturnsOnlyCoveredChoices()
    {
        var department = await DepartmentAsync();
        var designation = await DesignationAsync(department);
        await DesignationAsync(await DepartmentAsync(await BranchAsync()));
        var scope = new UserPermissionScope(false, new HashSet<Guid>(), new HashSet<Guid> { department });
        var (http, page) = await Scoped(scope)
                               .GETAsync<GetAnnouncementAudienceDesignationsEndpoint, AnnouncementQuery,
                                   Paging<AnnouncementDesignationChoiceResponse>>(
                                   new() { Filter = $"DepartmentId={department}", OrderBy = "Name desc" });
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        page.Count.ShouldBe(1);
        page.Data.Select(d => d.Id).ShouldBe([designation]);
        page.Data.Single().DepartmentId.ShouldBe(department);
        page.Data.Single().BranchId.ShouldBe(DefaultBranchId);
    }
}