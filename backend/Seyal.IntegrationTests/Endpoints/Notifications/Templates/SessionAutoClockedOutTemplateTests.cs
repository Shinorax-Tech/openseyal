using Microsoft.Extensions.DependencyInjection;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Services;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Notifications.Templates;

public class SessionAutoClockedOutTemplateTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task RenderAsync_WithoutCustomTemplate_UsesAutoCheckoutFallbackAndPayload()
    {
        using var scope = App.Services.CreateScope();
        var renderer = scope.ServiceProvider.GetRequiredService<ITemplateRenderingService>();

        var result = await renderer.RenderAsync(
                         DefaultOrganizationId,
                         null,
                         NotificationEventType.SessionAutoClockedOut,
                         NotificationChannel.Email,
                         new { Date = "Aug 17, 2026", CheckOutTime = "11:49 AM" });

        result.Subject.ShouldBe("Auto Clocked-Out");
        result.Body.ShouldContain("Aug 17, 2026");
        result.Body.ShouldContain("11:49 AM");
        result.Body.ShouldContain("location tracking was lost");
    }
}