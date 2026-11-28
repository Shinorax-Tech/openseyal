using System.Text.Json;
using Seyal.Features.Agent.Tools;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Agent.Tools;

public class DraftProfileUpdateToolTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task ExecuteAsync_ShouldReturnWidget_WithProvidedData()
    {
        var tool = new DraftProfileUpdateTool();
        var args = JsonSerializer.Serialize(
            new
            {
                phone = "1234567890",
                alternatePhone = "0987654321"
            });

        var result = await tool.ExecuteAsync(args, DefaultOrganizationId, DefaultEmployeeId, CancellationToken.None);

        result.IsWidget.ShouldBeTrue();
        var json = JsonSerializer.Serialize(result.WidgetData);
        json.ShouldContain("1234567890");
        json.ShouldContain("0987654321");
    }
}