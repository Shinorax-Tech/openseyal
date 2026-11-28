using System.Net;
using FastEndpoints;
using Seyal.Features.Announcements;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Announcements;

public class GetAnnouncementAudienceOptionsTests(SeyalAppFixture app) : AnnouncementTestBase(app)
{
    [Fact]
    public async Task GetAnnouncementAudienceOptions_Employee_ExposesNoPublishingCapability()
    {
        var (http, options) = await CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"))
                                  .GETAsync<GetAnnouncementAudienceOptionsEndpoint,
                                      AnnouncementAudienceOptionsResponse>();
        http.StatusCode.ShouldBe(HttpStatusCode.OK);
        options.CanCreate.ShouldBeFalse();
        options.ContentFormat.ShouldBe("markdown");
        options.ContentMaxLength.ShouldBe(10000);
    }
}