using System.Net;
using FastEndpoints;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Templates;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Notifications.Templates;

public class GetTemplateTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private async Task<Guid> CreateTemplateAsync()
    {
        var templateId = Guid.NewGuid();
        await ExecuteDbContextAsync(async db =>
        {
            db.NotificationTemplates.Add(
                new()
                {
                    Id = templateId,
                    OrganizationId = DefaultOrganizationId,
                    EventType = NotificationEventType.LeaveApproved,
                    Channel = NotificationChannel.Email,
                    SubjectTemplate = "Subject",
                    BodyTemplate = "Body"
                });
            await db.SaveChangesAsync();
        });

        return templateId;
    }

    [Fact]
    public async Task GetTemplate_ExistingTemplate_ReturnsTemplateAndOk()
    {
        var templateId = await CreateTemplateAsync();
        var client = CreateClient();

        var (rsp, res) =
            await client.GETAsync<GetTemplateEndpoint, GetTemplateRequest, NotificationTemplateResponse>(
                new() { Id = templateId });

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(templateId);
        res.EventType.ShouldBe(NotificationEventType.LeaveApproved);
        res.Channel.ShouldBe(NotificationChannel.Email);
        res.SubjectTemplate.ShouldBe("Subject");
        res.BodyTemplate.ShouldBe("Body");
        res.ConcurrencyToken.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task GetTemplate_NonExistingTemplate_ReturnsNotFound()
    {
        var client = CreateClient();

        var (rsp, _) = await client.GETAsync<GetTemplateEndpoint, GetTemplateRequest, EmptyResponse>(
                           new() { Id = Guid.NewGuid() });

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}