using System.Net;
using FastEndpoints;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Templates;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Notifications.Templates;

public class UpdateTemplateTests(SeyalAppFixture app) : SeyalTestBase(app)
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
                    SubjectTemplate = "Initial Subject",
                    BodyTemplate = "Initial Body"
                });
            await db.SaveChangesAsync();
        });

        return templateId;
    }

    [Fact]
    public async Task UpdateTemplate_ValidRequest_UpdatesAndReturnsTemplate()
    {
        var templateId = await CreateTemplateAsync();
        var client = CreateClient();

        // Get initial concurrency token
        var (_, initialRes) =
            await client.GETAsync<GetTemplateEndpoint, GetTemplateRequest, NotificationTemplateResponse>(
                new() { Id = templateId });

        var formattedIfMatch = $"\"{initialRes.ConcurrencyToken}\"";

        var updateReq = new UpdateTemplateRequest
        {
            Id = templateId,
            IfMatch = formattedIfMatch,
            SubjectTemplate = "Updated Subject: {{ EmployeeName }}",
            BodyTemplate = "Updated Body: {{ Date }}"
        };

        var idempotentClient = CreateIdempotentClient(formattedIfMatch);
        var (rsp, result) =
            await idempotentClient
                .PATCHAsync<UpdateTemplateEndpoint, UpdateTemplateRequest, NotificationTemplateResponse>(updateReq);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();

        // Verify update persisted
        var (_, finalRes) =
            await client.GETAsync<GetTemplateEndpoint, GetTemplateRequest, NotificationTemplateResponse>(
                new() { Id = templateId });

        finalRes.SubjectTemplate.ShouldBe("Updated Subject: {{ EmployeeName }}");
        finalRes.BodyTemplate.ShouldBe("Updated Body: {{ Date }}");
    }

    [Fact]
    public async Task UpdateTemplate_InvalidFluidSyntax_ReturnsBadRequest()
    {
        var templateId = await CreateTemplateAsync();
        var client = CreateClient();

        var (_, initialRes) =
            await client.GETAsync<GetTemplateEndpoint, GetTemplateRequest, NotificationTemplateResponse>(
                new() { Id = templateId });

        var formattedIfMatch = $"\"{initialRes.ConcurrencyToken}\"";

        var updateReq = new UpdateTemplateRequest
        {
            Id = templateId,
            IfMatch = formattedIfMatch,
            SubjectTemplate = "Invalid {{ tag",
            BodyTemplate = "Valid Body"
        };

        var idempotentClient = CreateIdempotentClient(formattedIfMatch);
        var (rsp, _) =
            await idempotentClient.PATCHAsync<UpdateTemplateEndpoint, UpdateTemplateRequest, EmptyResponse>(updateReq);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UpdateTemplate_StaleConcurrencyToken_ReturnsPreconditionFailed()
    {
        var templateId = await CreateTemplateAsync();

        var updateReq = new UpdateTemplateRequest
        {
            Id = templateId,
            IfMatch = "\"999999\"",
            SubjectTemplate = "Updated Subject",
            BodyTemplate = "Updated Body"
        };

        var idempotentClient = CreateIdempotentClient("\"999999\"");
        var (rsp, _) =
            await idempotentClient.PATCHAsync<UpdateTemplateEndpoint, UpdateTemplateRequest, EmptyResponse>(updateReq);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task UpdateTemplate_NonExistingTemplate_ReturnsNotFound()
    {
        var updateReq = new UpdateTemplateRequest
        {
            Id = Guid.NewGuid(),
            IfMatch = "\"12345\"",
            SubjectTemplate = "Subject",
            BodyTemplate = "Body"
        };

        var idempotentClient = CreateIdempotentClient("\"12345\"");
        var (rsp, _) =
            await idempotentClient.PATCHAsync<UpdateTemplateEndpoint, UpdateTemplateRequest, EmptyResponse>(updateReq);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}