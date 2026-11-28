using System.Text.Json;
using Seyal.Features.Agent.Tools;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Agent.Tools;

public class DraftManualPunchCorrectionToolTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData("2026-10-14T09:00:00Z"), InlineData("2026-10-14T09:00:00+05:30")]
    public async Task ExecuteAsync_RejectsPunchesWithOffsets(string checkIn)
    {
        var result = await new DraftManualPunchCorrectionTool().ExecuteAsync(
                         JsonSerializer.Serialize(
                             new
                             {
                                 date = "2026-10-14",
                                 checkIn,
                                 reasonType = "ForgotToPunch",
                                 reason = "Correction"
                             }),
                         DefaultOrganizationId,
                         DefaultEmployeeId,
                         TestContext.Current.CancellationToken);
        result.IsWidget.ShouldBeFalse();
        result.LlmMessage.ShouldContain("branch-local");
    }

    [Fact]
    public async Task ExecuteAsync_CorrectionWidgetUsesEndpointPayload()
    {
        var sessionId = Guid.NewGuid();
        var result = await new DraftManualPunchCorrectionTool().ExecuteAsync(
                         JsonSerializer.Serialize(
                             new
                             {
                                 sessionId,
                                 date = "2026-10-14",
                                 checkIn = "2026-10-14T09:00:00",
                                 checkOut = "2026-10-14T17:00:00",
                                 reasonType = "WrongPunchTime",
                                 reason = "Correction"
                             }),
                         DefaultOrganizationId,
                         DefaultEmployeeId,
                         TestContext.Current.CancellationToken);
        result.IsWidget.ShouldBeTrue();
        var json = JsonSerializer.SerializeToElement(result.WidgetData);
        json.GetProperty("sessionId").GetGuid().ShouldBe(sessionId);
        json.GetProperty("reasonType").GetString().ShouldBe("WrongPunchTime");
        json.TryGetProperty("checkIn", out _).ShouldBeTrue();
        json.TryGetProperty("checkInTime", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReturnWidget_WithProvidedArgs()
    {
        var tool = new DraftManualPunchCorrectionTool();
        var args = JsonSerializer.Serialize(
            new
            {
                date = "2024-05-10",
                checkIn = "2024-05-10T09:00:00",
                reasonType = "ForgotToPunch",
                reason = "Forgot to swipe in"
            });

        var result = await tool.ExecuteAsync(args, DefaultOrganizationId, DefaultEmployeeId, CancellationToken.None);

        result.IsWidget.ShouldBeTrue();
        var json = JsonSerializer.Serialize(result.WidgetData);
        json.ShouldContain("2024-05-10");
        json.ShouldContain("09:00");
        json.ShouldContain("Forgot to swipe in");
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReturnError_WhenDateIsInvalid()
    {
        var tool = new DraftManualPunchCorrectionTool();
        var args = JsonSerializer.Serialize(
            new
            {
                date = "invalid-date",
                reason = "Test"
            });

        var result = await tool.ExecuteAsync(args, DefaultOrganizationId, DefaultEmployeeId, CancellationToken.None);

        result.IsWidget.ShouldBeFalse();
        result.LlmMessage.ShouldContain("Invalid date format");
    }
}