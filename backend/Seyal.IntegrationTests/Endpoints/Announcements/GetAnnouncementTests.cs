using System.Net;
using FastEndpoints;
using Seyal.Features.Announcements;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Announcements;

public class GetAnnouncementTests(SeyalAppFixture app) : AnnouncementTestBase(app)
{
    [Fact]
    public async Task GetAnnouncement_UnknownId_ReturnsNotFound()
    {
        var (http, _) =
            await CreateClient().GETAsync<GetAnnouncementEndpoint, AnnouncementIdRequest, AnnouncementResponse>(
                new() { Id = Guid.NewGuid() });
        http.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetAnnouncement_AuthorLostScope_IsHiddenButGlobalManagerCanRead()
    {
        var a = await CreateAsync();
        var (denied, _) = await Scoped(new(false, new HashSet<Guid> { DefaultBranchId }))
                              .GETAsync<GetAnnouncementEndpoint, AnnouncementIdRequest, AnnouncementResponse>(
                                  new() { Id = a.Id });
        denied.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var (allowed, detail) = await CreateClient()
                                    .GETAsync<GetAnnouncementEndpoint, AnnouncementIdRequest, AnnouncementResponse>(
                                        new() { Id = a.Id });
        allowed.StatusCode.ShouldBe(HttpStatusCode.OK);
        detail.Id.ShouldBe(a.Id);
    }
}