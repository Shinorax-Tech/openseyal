using System.Text.Json;
using Seyal.Features.Agent.Tools;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Agent.Tools;

public class DraftReimbursementClaimToolTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task ExecuteAsync_ShouldReturnWidget_WithCorrectData()
    {
        // Arrange
        var tool = new DraftReimbursementClaimTool();
        var args = JsonSerializer.Serialize(
            new
            {
                amount = 150.50,
                reimbursementType = "InternetReimbursement",
                description = "Monthly internet bill"
            });

        // Act
        var result = await tool.ExecuteAsync(args, DefaultOrganizationId, DefaultEmployeeId, CancellationToken.None);

        // Assert
        result.IsWidget.ShouldBeTrue();
        result.WidgetData.ShouldNotBeNull();

        var json = JsonSerializer.Serialize(result.WidgetData);
        json.ShouldContain("\"amount\":150.5");
        json.ShouldContain("\"reimbursementType\":\"InternetReimbursement\"");
        json.ShouldContain("\"description\":\"Monthly internet bill\"");
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReturnError_WhenTypeIsInvalid()
    {
        // Arrange
        var tool = new DraftReimbursementClaimTool();
        var args = JsonSerializer.Serialize(
            new
            {
                amount = 150.50,
                reimbursementType = "InvalidType",
                description = "Monthly internet bill"
            });

        // Act
        var result = await tool.ExecuteAsync(args, DefaultOrganizationId, DefaultEmployeeId, CancellationToken.None);

        // Assert
        result.IsWidget.ShouldBeFalse();
        result.LlmMessage.ShouldContain("Error: Invalid reimbursement type");
    }
}