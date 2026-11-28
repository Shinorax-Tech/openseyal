using System.Net;
using FastEndpoints;
using Seyal.Domain.Enums;
using Seyal.Features.Announcements;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Announcements;

public class CancelAnnouncementScheduleTests(SeyalAppFixture app) : AnnouncementTestBase(app)
{
    [Fact]
    public async Task CancelAnnouncementSchedule_Scheduled_ReturnsEditableDraft()
    {
        var a = await PublishAsync(await CreateAsync(), Now.AddHours(1));
        var (http, draft) = await CreateIdempotentClient(a.ConcurrencyToken)
                                .POSTAsync<CancelAnnouncementScheduleEndpoint, AnnouncementActionRequest,
                                    AnnouncementResponse>(new() { Id = a.Id });
        http.StatusCode.ShouldBe(HttpStatusCode.OK);
        draft.Status.ShouldBe(AnnouncementStatus.Draft);
        draft.ScheduledFor.ShouldBeNull();
        draft.Capabilities.CanPublish.ShouldBeTrue();
    }
}