using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Models;
using Seyal.Features.Notifications.Templates;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Notifications.Templates;

public class PreviewTemplateTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private static PreviewTemplateRequest Request()
        => new()
        {
            EventType = NotificationEventType.LeaveRequested, Channel = NotificationChannel.PushApi,
            SubjectTemplate = "For {{ EmployeeName | upcase }}",
            BodyTemplate = "<p>{% if TotalDays > 1 %}{{ TotalDays }} days{% endif %}</p>",
            SampleData = new() { ["EmployeeName"] = "Test Person", ["TotalDays"] = "3" }
        };

    [Fact]
    public async Task Preview_RendersDraftWithoutSaving()
    {
        var before = await ExecuteDbContextAsync(db => db.NotificationTemplates.AsNoTracking().CountAsync());
        var (rsp, result) = await CreateIdempotentClient()
                                .POSTAsync<PreviewTemplateEndpoint, PreviewTemplateRequest, TemplateRenderResult>(
                                    Request());
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.Subject.ShouldBe("For TEST PERSON");
        result.Body.ShouldBe("3 days");
        var after = await ExecuteDbContextAsync(db => db.NotificationTemplates.AsNoTracking().CountAsync());
        after.ShouldBe(before);
    }

    [Theory, InlineData("syntax"), InlineData("number"), InlineData("unknown"), InlineData("steps")]
    public async Task Preview_InvalidInput_ReturnsBadRequest(string problem)
    {
        var req = Request();
        if (problem == "syntax")
            req.SubjectTemplate = "{{ broken";
        if (problem == "number")
            req.SampleData["TotalDays"] = "invalid";
        if (problem == "unknown")
            req.SampleData["NotAVariable"] = "test";
        if (problem == "steps")
            req.BodyTemplate = "{% for i in (1..100000) %}{{ i }}{% endfor %}";
        var (rsp, _) = await CreateIdempotentClient()
                           .POSTAsync<PreviewTemplateEndpoint, PreviewTemplateRequest, EmptyResponse>(req);
        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Preview_ForeignBranch_IsRejected()
    {
        var req = Request();
        req.BranchId = Guid.NewGuid();
        var (rsp, _) = await CreateIdempotentClient()
                           .POSTAsync<PreviewTemplateEndpoint, PreviewTemplateRequest, EmptyResponse>(req);
        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}