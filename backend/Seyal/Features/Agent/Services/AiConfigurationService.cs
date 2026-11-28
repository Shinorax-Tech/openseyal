using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Seyal.Data;
using Seyal.Domain.Entities;

namespace Seyal.Features.Agent.Services;

public interface IAiConfigurationService
{
    Task<SystemAiConfiguration> GetConfigurationAsync(CancellationToken ct = default);

    Task<SystemAiConfiguration> UpdateConfigurationAsync(string systemPrompt,
                                                         string modelName,
                                                         CancellationToken ct = default);

    Task<SystemAiConfiguration> UpdateConfigurationAsync(string systemPrompt,
                                                         string modelName,
                                                         uint? expectedXmin,
                                                         CancellationToken ct = default);
}

public class AiConfigurationService(AppDbContext dbContext, IDistributedCache cache) : IAiConfigurationService
{
    private const string CacheKey = "seyal:ai:system_config";

    public async Task<SystemAiConfiguration> GetConfigurationAsync(CancellationToken ct = default)
    {
        var cached = await cache.GetStringAsync(CacheKey, ct);

        if (!string.IsNullOrEmpty(cached))
            return JsonSerializer.Deserialize<SystemAiConfiguration>(cached)!;

        var config = await dbContext.SystemAiConfigurations.FirstOrDefaultAsync(ct);

        if (config == null)
        {
            config = new()
            {
                SystemPrompt = "You are Seyal, a helpful HR and Payroll AI assistant.",
                ModelName = "<empty>"
            };
            dbContext.SystemAiConfigurations.Add(config);
            await dbContext.SaveChangesAsync(ct);
        }

        await cache.SetStringAsync(
            CacheKey,
            JsonSerializer.Serialize<SystemAiConfiguration>(config),
            new() { AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24) },
            ct);

        return config;
    }

    public async Task<SystemAiConfiguration> UpdateConfigurationAsync(string systemPrompt,
                                                                      string modelName,
                                                                      CancellationToken ct = default)
        => await UpdateConfigurationAsync(systemPrompt, modelName, null, ct);

    public async Task<SystemAiConfiguration> UpdateConfigurationAsync(string systemPrompt,
                                                                      string modelName,
                                                                      uint? expectedXmin,
                                                                      CancellationToken ct = default)
    {
        var config = await dbContext.SystemAiConfigurations.FirstOrDefaultAsync(ct);

        if (config == null)
        {
            config = new() { SystemPrompt = systemPrompt, ModelName = modelName };
            dbContext.SystemAiConfigurations.Add(config);
        }
        else
        {
            if (expectedXmin.HasValue)
                dbContext.Entry(config).Property(c => c.xmin).OriginalValue = expectedXmin.Value;

            config.SystemPrompt = systemPrompt;
            config.ModelName = modelName;
        }

        await dbContext.SaveChangesAsync(ct);

        await cache.SetStringAsync(
            CacheKey,
            JsonSerializer.Serialize<SystemAiConfiguration>(config),
            new() { AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24) },
            ct);

        return config;
    }
}