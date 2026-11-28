using System.Net;
using FastEndpoints;
using Seyal.Domain.Enums;
using Seyal.Features.Announcements;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Announcements;

public class ArchiveAnnouncementTests(SeyalAppFixture app) : AnnouncementTestBase(app)
{
    [Fact]
    public async Task ArchiveAnnouncement_Published_RemovesFromFeedAndPreservesStatistics()
    {
        var a = await PublishAsync(await CreateAsync());
        var (http, archived) = await CreateIdempotentClient(a.ConcurrencyToken)
                                   .POSTAsync<ArchiveAnnouncementEndpoint, AnnouncementActionRequest,
                                       AnnouncementResponse>(new() { Id = a.Id });
        http.StatusCode.ShouldBe(HttpStatusCode.OK);
        archived.Status.ShouldBe(AnnouncementStatus.Archived);
        var (hidden, _) = await CreateClient()
                              .GETAsync<GetAnnouncementFeedItemEndpoint, AnnouncementIdRequest, AnnouncementResponse>(
                                  new() { Id = a.Id });
        hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var (_, stats) = await CreateClient()
                             .GETAsync<GetAnnouncementStatsEndpoint, AnnouncementIdRequest, AnnouncementStatsResponse>(
                                 new() { Id = a.Id });
        stats.TotalTargeted.ShouldBe(1);
    }
}