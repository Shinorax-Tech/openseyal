using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities.Notifications;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Templates;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Notifications.Templates;

public class GetTemplatesTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private async Task CreateTemplatesAsync()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.NotificationTemplates.AddRange(
                new NotificationTemplate
                {
                    OrganizationId = DefaultOrganizationId,
                    EventType = NotificationEventType.LeaveApproved,
                    Channel = NotificationChannel.Email,
                    SubjectTemplate = "Sub 1",
                    BodyTemplate = "Body 1"
                },
                new NotificationTemplate
                {
                    OrganizationId = DefaultOrganizationId,
                    EventType = NotificationEventType.LeaveRequested,
                    Channel = NotificationChannel.PushApi,
                    SubjectTemplate = "Sub 2",
                    BodyTemplate = "Body 2"
                });
            await db.SaveChangesAsync();
        });
    }

    [Fact]
    public async Task GetTemplates_NoFilter_ReturnsAllTemplatesAndOk()
    {
        await CreateTemplatesAsync();
        var client = CreateClient();

        var (rsp, res) =
            await client.GETAsync<GetTemplatesEndpoint, GetTemplatesRequest, Paging<NotificationTemplateResponse>>(
                new());

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Count.ShouldBeGreaterThanOrEqualTo(2);
        res.Data.Any(t => t.SubjectTemplate == "Sub 1").ShouldBeTrue();
        res.Data.Any(t => t.SubjectTemplate == "Sub 2").ShouldBeTrue();
    }

    [Fact]
    public async Task GetTemplates_FilterByChannel_ReturnsFilteredTemplates()
    {
        await CreateTemplatesAsync();
        var client = CreateClient();

        var req = new GetTemplatesRequest
        {
            Filter = "Channel=Email"
        };

        var (rsp, res) =
            await client.GETAsync<GetTemplatesEndpoint, GetTemplatesRequest, Paging<NotificationTemplateResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.All(t => t.Channel == NotificationChannel.Email).ShouldBeTrue();
    }
}