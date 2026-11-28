using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Services;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Notifications.Templates;

public class ResignationTemplateTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(NotificationEventType.ResignationSubmitted),
     InlineData(NotificationEventType.ResignationApproved), InlineData(NotificationEventType.ResignationRejected),
     InlineData(NotificationEventType.ResignationWithdrawn),
     InlineData(NotificationEventType.ResignationWithdrawalRequested),
     InlineData(NotificationEventType.ResignationWithdrawalApproved),
     InlineData(NotificationEventType.ResignationWithdrawalRejected)]
    public async Task RenderAsync_WithoutCustomTemplate_UsesResignationFallbackAndPayload(NotificationEventType type)
    {
        await ExecuteDbContextAsync(async db =>
        {
            var renderer = new TemplateRenderingService(
                db,
                App.Services.GetRequiredService<IDistributedCache>());

            foreach (var channel in new[] { NotificationChannel.Email, NotificationChannel.PushApi })
            {
                var result = await renderer.RenderAsync(
                                 DefaultOrganizationId,
                                 DefaultBranchId,
                                 type,
                                 channel,
                                 new
                                 {
                                     EmployeeName = "Test Employee", LastWorkingDay = "2026-11-15",
                                     Reason = "Recorded decision"
                                 });
                result.Subject.ShouldNotBe("System Notification");
                result.Subject.ShouldNotContain("{{");
                result.Body.ShouldNotContain("{{");
                result.Body.ShouldNotBeNullOrWhiteSpace();
            }
        });
    }
}