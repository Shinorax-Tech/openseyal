using System.Net;
using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Templates;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Notifications.Templates;

public class CreateTemplateTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private async Task<Guid> CreateBranchAsync()
    {
        var branchId = Guid.NewGuid();
        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
            {
                Id = branchId,
                OrganizationId = DefaultOrganizationId,
                Name = $"Branch_{Guid.NewGuid():N}",
                Code = $"COD_{Guid.NewGuid():N}"[..10]
            };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();
        });

        return branchId;
    }

    [Fact]
    public async Task CreateTemplate_ValidRequest_CreatesAndReturnsCreated()
    {
        var request = new CreateTemplateRequest
        {
            EventType = NotificationEventType.LeaveRequested,
            Channel = NotificationChannel.Email,
            SubjectTemplate = "Leave Request: {{ EmployeeName }}",
            BodyTemplate = "Hi {{ SupervisorName }}, {{ EmployeeName }} requested leave."
        };

        var client = CreateIdempotentClient();
        var (rsp, res) =
            await client
                .POSTAsync<CreateTemplateEndpoint, CreateTemplateRequest, NotificationTemplateResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag!.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        rsp.Headers.Location.ShouldNotBeNull();
        var (detailHttp, detail) =
            await client.GETAsync<GetTemplateEndpoint, GetTemplateRequest, NotificationTemplateResponse>(
                new() { Id = res.Id });
        detailHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonSerializer.Serialize(res).ShouldBe(JsonSerializer.Serialize(detail));

        res.SubjectTemplate.ShouldBe(request.SubjectTemplate);
        res.BodyTemplate.ShouldBe(request.BodyTemplate);

        // Verify database entry
        var template = await ExecuteDbContextAsync(async db =>
                           await db.NotificationTemplates.AsNoTracking()
                                   .FirstOrDefaultAsync(t => t.Id == res.Id));

        template.ShouldNotBeNull();
        template.EventType.ShouldBe(NotificationEventType.LeaveRequested);
        template.Channel.ShouldBe(NotificationChannel.Email);
        template.SubjectTemplate.ShouldBe(request.SubjectTemplate);
        template.BodyTemplate.ShouldBe(request.BodyTemplate);
    }

    [Fact]
    public async Task CreateTemplate_InvalidFluidSyntax_ReturnsBadRequest()
    {
        var request = new CreateTemplateRequest
        {
            EventType = NotificationEventType.LeaveApproved,
            Channel = NotificationChannel.Email,
            SubjectTemplate = "Invalid: {{ EmployeeName", // missing closing brace
            BodyTemplate = "Hi {{ EmployeeName }}, approved."
        };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.POSTAsync<CreateTemplateEndpoint, CreateTemplateRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateTemplate_DuplicateScope_ReturnsConflict()
    {
        // First create a template directly
        var existingId = Guid.NewGuid();
        await ExecuteDbContextAsync(async db =>
        {
            db.NotificationTemplates.Add(
                new()
                {
                    Id = existingId,
                    OrganizationId = DefaultOrganizationId,
                    EventType = NotificationEventType.LeaveRequested,
                    Channel = NotificationChannel.PushApi,
                    SubjectTemplate = "Subject",
                    BodyTemplate = "Body"
                });
            await db.SaveChangesAsync();
        });

        var request = new CreateTemplateRequest
        {
            EventType = NotificationEventType.LeaveRequested,
            Channel = NotificationChannel.PushApi,
            SubjectTemplate = "Subject new",
            BodyTemplate = "Body new"
        };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.POSTAsync<CreateTemplateEndpoint, CreateTemplateRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task CreateTemplate_InvalidBranchId_ReturnsBadRequest()
    {
        var request = new CreateTemplateRequest
        {
            BranchId = Guid.NewGuid(), // Invalid/foreign branch ID
            EventType = NotificationEventType.LeaveRequested,
            Channel = NotificationChannel.Email,
            SubjectTemplate = "Subject",
            BodyTemplate = "Body"
        };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.POSTAsync<CreateTemplateEndpoint, CreateTemplateRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}