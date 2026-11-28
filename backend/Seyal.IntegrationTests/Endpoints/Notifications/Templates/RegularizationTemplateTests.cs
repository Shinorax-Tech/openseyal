using Microsoft.Extensions.DependencyInjection;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Services;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Notifications.Templates;

public class RegularizationTemplateTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(NotificationEventType.AttendanceRegularizationRequested, NotificationChannel.Email),
     InlineData(NotificationEventType.AttendanceRegularizationApproved, NotificationChannel.Email),
     InlineData(NotificationEventType.AttendanceRegularizationRejected, NotificationChannel.Email),
     InlineData(NotificationEventType.AttendanceRegularizationRequested, NotificationChannel.PushApi),
     InlineData(NotificationEventType.AttendanceRegularizationApproved, NotificationChannel.PushApi),
     InlineData(NotificationEventType.AttendanceRegularizationRejected, NotificationChannel.PushApi)]
    public async Task FallbackRendersDateAndDecision(NotificationEventType type, NotificationChannel channel)
    {
        using var scope = App.Services.CreateScope();
        var renderer = scope.ServiceProvider.GetRequiredService<ITemplateRenderingService>();
        var rendered = await renderer.RenderAsync(
                           DefaultOrganizationId,
                           DefaultBranchId,
                           type,
                           channel,
                           new
                           {
                               EmployeeName = "Test Worker", Date = "2026-10-14", CheckIn = "09:00", CheckOut = "17:00",
                               Timezone = "UTC", Reason = "Forgot", RejectedReason = "Wrong date"
                           });
        rendered.Body.ShouldContain("2026-10-14");
        rendered.Subject.ShouldContain("regularization");

        if (type == NotificationEventType.AttendanceRegularizationRejected)
            rendered.Body.ShouldContain("Wrong date");
        else
        {
            rendered.Body.ShouldContain("09:00");
            rendered.Body.ShouldContain("UTC");
        }
    }
}