using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Seyal.Features.Agent.Services;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Agent.Services;

[Collection("AI configuration")]
public class AiConfigurationServiceTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetConfiguration_ShouldSeedDefault_WhenNoneExists()
    {
        // Arrange
        var service = App.Services.GetRequiredService<IAiConfigurationService>();

        // Ensure table is empty
        await ExecuteDbContextAsync(async db =>
        {
            var existing = db.SystemAiConfigurations.ToList();
            db.SystemAiConfigurations.RemoveRange(existing);
            await db.SaveChangesAsync();
        });
        await App.Services.GetRequiredService<IDistributedCache>()
                 .RemoveAsync("seyal:ai:system_config");

        // Act
        var config = await service.GetConfigurationAsync();

        // Assert
        config.ShouldNotBeNull();
        config.SystemPrompt.ShouldContain("You are Seyal");
        config.ModelName.ShouldBe("<empty>");

        // Verify it was saved
        await ExecuteDbContextAsync(db =>
        {
            db.SystemAiConfigurations.Count().ShouldBe(1);

            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task UpdateConfiguration_ShouldModifyExistingAndInvalidateCache()
    {
        // Arrange
        var service = App.Services.GetRequiredService<IAiConfigurationService>();

        // Ensure a config exists
        await service.GetConfigurationAsync();

        // Act
        await service.UpdateConfigurationAsync("New Prompt", "gpt-4");

        // Assert
        var updatedConfig = await service.GetConfigurationAsync(); // Should fetch new from DB because cache was cleared
        updatedConfig.SystemPrompt.ShouldBe("New Prompt");
        updatedConfig.ModelName.ShouldBe("gpt-4");

        await ExecuteDbContextAsync(db =>
        {
            db.SystemAiConfigurations.Count().ShouldBe(1); // Only 1 row should exist

            return Task.CompletedTask;
        });
    }
}