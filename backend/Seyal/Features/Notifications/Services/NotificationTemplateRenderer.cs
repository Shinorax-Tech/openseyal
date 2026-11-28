using System.Net;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Fluid;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Services;

public static partial class NotificationTemplateRenderer
{
    public static async Task<TemplateRenderResult> RenderAsync(string subjectTemplate,
                                                               string bodyTemplate,
                                                               NotificationChannel channel,
                                                               Dictionary<string, object> payload,
                                                               bool preview = false,
                                                               CancellationToken ct = default)
    {
        var parser = new FluidParser();
        var options = preview
                          ? new TemplateOptionsBuilder().WithMaxSteps(10000).WithMaxRecursion(50).Build()
                          : TemplateOptions.Default;
        var context = new TemplateContext(payload, options);
        var plainText = channel is NotificationChannel.InApp or NotificationChannel.PushApi;

        // Encode interpolations, so only markup from the template is removed.
        ValueTask<string> RenderTemplateAsync(IFluidTemplate template)
            => plainText ? template.RenderAsync(context, HtmlEncoder.Default) : template.RenderAsync(context);

        ct.ThrowIfCancellationRequested();
        var subject = parser.TryParse(subjectTemplate, out var parsedSubject, out _)
                          ? await RenderTemplateAsync(parsedSubject)
                          : string.Empty;
        ct.ThrowIfCancellationRequested();
        var body = parser.TryParse(bodyTemplate, out var parsedBody, out _)
                       ? await RenderTemplateAsync(parsedBody)
                       : string.Empty;
        ct.ThrowIfCancellationRequested();

        if (plainText)
        {
            subject = ToPlainText(subject);
            body = ToPlainText(body);
        }

        subject = Truncate(subject, channel == NotificationChannel.InApp ? 256 : 200);
        body = Truncate(body, channel == NotificationChannel.InApp ? 2000 : 10000);

        return new(subject.Trim(), body.Trim());
    }

    private static string Truncate(string value, int limit)
    {
        if (value.Length <= limit)
            return value;

        return value[..(char.IsHighSurrogate(value[limit - 1]) ? limit - 1 : limit)];
    }

    private static string ToPlainText(string value)
    {
        var stripped = HtmlMarkupRegex().Replace(value, match => match.Groups["boundary"].Success ? " " : "");
        var decoded = WebUtility.HtmlDecode(stripped);

        return (stripped == value ? decoded : WhitespaceRegex().Replace(decoded, " ")).Trim();
    }

    [GeneratedRegex(
        """
        <!--[\s\S]*?-->
        | <(?:
            (?<boundary> /?(?:address|article|aside|blockquote|br|caption|dd|div|dl|dt|fieldset|
                figcaption|figure|footer|form|h[1-6]|header|hr|li|main|nav|ol|p|pre|section|
                table|tbody|td|tfoot|th|thead|tr|ul))
            | /?(?:a|abbr|b|bdi|bdo|cite|code|del|em|i|img|ins|kbd|label|mark|q|s|samp|
                script|small|span|strong|style|sub|sup|time|u|var|wbr)
          )(?=[\s/>])(?:[^<>"']|"[^"]*"|'[^']*')*>
        """,
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex HtmlMarkupRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}