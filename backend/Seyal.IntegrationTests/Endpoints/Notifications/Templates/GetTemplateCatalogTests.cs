using System.Net;
using FastEndpoints;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Templates;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Notifications.Templates;

public class GetTemplateCatalogTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task Catalog_ReturnsEveryEventAndMatchingCapabilities()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Permissions", "notification_templates.manage");
        var (rsp, result) = await client.GETAsync<GetTemplateCatalogEndpoint, TemplateCatalogResponse>();
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.CanManageOrganization.ShouldBeTrue();
        result.Events.Select(e => e.EventType).ShouldBe(Enum.GetValues<NotificationEventType>());
        var invited = result.Events.Single(e => e.EventType == NotificationEventType.EmployeeInvited);
        invited.OrganizationOnly.ShouldBeTrue();
        invited.DeliverableChannels.ShouldBe([NotificationChannel.Email]);
        invited.Variables.Select(v => v.Name).ShouldContain("InviterName");
        result.Events.All(e => e.Variables.All(v => !string.IsNullOrEmpty(v.SampleValue))).ShouldBeTrue();
    }

    [Fact]
    public async Task Catalog_WithoutPermission_IsForbidden()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        var response = await client.GETAsync<GetTemplateCatalogEndpoint, EmptyResponse>();
        response.Response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}