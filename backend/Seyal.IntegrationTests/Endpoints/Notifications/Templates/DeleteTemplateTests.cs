using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Notifications;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Templates;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Notifications.Templates;

public class DeleteTemplateTests(SeyalAppFixture app) : SeyalTestBase(app)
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
    public async Task DeleteTemplate_ExistingTemplate_DeletesAndReturnsNoContent()
    {
        var templateId = await CreateTemplateAsync();
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<NotificationTemplate>(templateId));

        var rsp = await client.DELETEAsync<DeleteTemplateEndpoint, DeleteTemplateRequest>(new() { Id = templateId });

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Verify deletion in database (should be soft-deleted or fully removed)
        var templateExists = await ExecuteDbContextAsync(async db =>
                                 await db.NotificationTemplates.AnyAsync(t => t.Id == templateId));

        templateExists.ShouldBeFalse();
    }

    [Fact]
    public async Task DeleteTemplate_NonExistingTemplate_ReturnsNotFound()
    {
        var client = CreateIdempotentClient("0");

        var rsp =
            await client.DELETEAsync<DeleteTemplateEndpoint, DeleteTemplateRequest>(new() { Id = Guid.NewGuid() });

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}