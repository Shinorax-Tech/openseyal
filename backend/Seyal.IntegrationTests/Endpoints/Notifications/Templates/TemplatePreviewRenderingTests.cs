using System.Globalization;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Services;
using Seyal.Features.Notifications.Templates;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Notifications.Templates;

public class TemplatePreviewRenderingTests
{
    [Fact]
    public async Task Preview_AllDefaults_MatchDeliveryRenderer()
    {
        foreach (var type in Enum.GetValues<NotificationEventType>())
        {
            var definition = TemplateCatalog.Get(type);
            var payload = definition.Variables.ToDictionary(
                v => v.Name,
                v => v.Type == "number"
                         ? (object)decimal.Parse(v.SampleValue, CultureInfo.InvariantCulture)
                         : v.SampleValue);

            foreach (var channel in Enum.GetValues<NotificationChannel>())
            {
                var live = await NotificationTemplateRenderer.RenderAsync(
                               definition.DefaultSubjectTemplate,
                               definition.DefaultBodyTemplate,
                               channel,
                               payload);
                var preview = await NotificationTemplateRenderer.RenderAsync(
                                  definition.DefaultSubjectTemplate,
                                  definition.DefaultBodyTemplate,
                                  channel,
                                  payload,
                                  true);
                preview.ShouldBe(live);
                preview.Subject.ShouldNotContain("{{");
                preview.Body.ShouldNotContain("{{");
            }
        }
    }

    [Theory, InlineData(NotificationChannel.InApp), InlineData(NotificationChannel.PushApi)]
    public async Task PlainTextChannelsPreserveParagraphBoundariesInSystemTemplates(NotificationChannel channel)
    {
        var announcement = SystemNotificationTemplates.Get(NotificationEventType.AnnouncementPublished);
        var announcementResult = await NotificationTemplateRenderer.RenderAsync(
                                     announcement.Subject,
                                     announcement.Body,
                                     channel,
                                     new() { ["Title"] = "Q4 Update" });
        announcementResult.Body.ShouldStartWith("Q4 Update A new announcement is available.");
    }

    [Theory, InlineData(NotificationChannel.InApp), InlineData(NotificationChannel.PushApi)]
    public async Task PlainTextChannelsPreserveLiteralAngleBracketsAndDecodeValuesOnce(NotificationChannel channel)
    {
        const string note = "Requested < 3 days > 1 day, <b>literally</b> &lt; unchanged";
        var result = await NotificationTemplateRenderer.RenderAsync(
                         "{{ Note }}",
                         """<div>Reason: <strong title="1 > 0">{{ Note }}</strong></div><ul><li>First</li><li>Second<br/>line</li></ul>""",
                         channel,
                         new() { ["Note"] = note });

        result.Subject.ShouldBe(note);
        result.Body.ShouldBe($"Reason: {note} First Second line");
    }

    [Theory, InlineData(NotificationChannel.InApp), InlineData(NotificationChannel.PushApi)]
    public async Task PlainTextTemplatesPreserveLineBreaksAndComparisons(NotificationChannel channel)
    {
        const string body = "Requested < 3 days > 1 day\nKeep <placeholder>";
        var result = await NotificationTemplateRenderer.RenderAsync("", body, channel, new());

        result.Body.ShouldBe(body);
    }

    [Theory, InlineData(NotificationChannel.InApp), InlineData(NotificationChannel.PushApi)]
    public async Task PlainTextChannelsRespectExplicitLiquidEscaping(NotificationChannel channel)
    {
        var result = await NotificationTemplateRenderer.RenderAsync(
                         "{{ Note | escape }}",
                         "<p>{{ Note | escape }}</p>",
                         channel,
                         new() { ["Note"] = "<b> &" });

        result.Subject.ShouldBe("<b> &");
        result.Body.ShouldBe("<b> &");
    }

    [Fact]
    public async Task InAppTruncatesAfterRemovingMarkupAndWhitespace()
    {
        var title = new string('s', 256);
        var body = new string('b', 2000);
        var result = await NotificationTemplateRenderer.RenderAsync(
                         $"<p>{title}!</p>",
                         $"<div>{body}!</div>",
                         NotificationChannel.InApp,
                         new());

        result.Subject.ShouldBe(title);
        result.Body.ShouldBe(body);
    }

    [Theory, InlineData(NotificationEventType.ReimbursementApproved, "ComponentName", "ApprovedAmount"),
     InlineData(NotificationEventType.FbpDeclarationSubmitted, "EmployeeName", "FiscalYear"),
     InlineData(NotificationEventType.TaxDeclarationSubmitted, "EmployeeName", "FiscalYear"),
     InlineData(NotificationEventType.SalaryRevisionCreated, "EmployeeName", "EffectiveFrom"),
     InlineData(NotificationEventType.PayDeductionCreated, "Date", "Days")]
    public async Task InboxDefaultsRenderRelevantPayloadFields(NotificationEventType type,
                                                               string firstField,
                                                               string secondField)
    {
        var template = SystemNotificationTemplates.Get(type);
        var result = await NotificationTemplateRenderer.RenderAsync(
                         template.Subject,
                         template.Body,
                         NotificationChannel.InApp,
                         new() { [firstField] = "first-value", [secondField] = "second-value" });

        result.Body.ShouldContain("first-value");
        result.Body.ShouldContain("second-value");
        result.Body.ShouldNotContain("Open Payroll");
    }

    [Fact]
    public async Task Preview_UsesDeliveryOutputLimits()
    {
        var result = await NotificationTemplateRenderer.RenderAsync(
                         new('s', 256),
                         new('b', 12000),
                         NotificationChannel.Email,
                         new(),
                         true);
        result.Subject.Length.ShouldBe(200);
        result.Body.Length.ShouldBe(10000);
    }
}