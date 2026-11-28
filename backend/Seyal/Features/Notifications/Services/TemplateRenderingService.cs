using Microsoft.Extensions.Caching.Distributed;
using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Services;

public interface ITemplateRenderingService
{
    Task<TemplateRenderResult> RenderAsync(Guid organizationId,
                                           Guid? branchId,
                                           NotificationEventType eventType,
                                           NotificationChannel channel,
                                           object payload,
                                           CancellationToken ct = default);

    Task InvalidateTemplateCacheAsync(Guid organizationId,
                                      Guid? branchId,
                                      NotificationEventType eventType,
                                      NotificationChannel channel,
                                      CancellationToken ct = default);
}

public class TemplateRenderingService(AppDbContext dbContext,
                                      IDistributedCache cache) : ITemplateRenderingService
{
    private static readonly DistributedCacheEntryOptions _cacheOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24)
    };

    public async Task<TemplateRenderResult> RenderAsync(Guid organizationId,
                                                        Guid? branchId,
                                                        NotificationEventType eventType,
                                                        NotificationChannel channel,
                                                        object payload,
                                                        CancellationToken ct = default)
    {
        var (subjectTemplateStr, bodyTemplateStr) =
            await GetTemplateStringsAsync(organizationId, branchId, eventType, channel, ct);

        return await NotificationTemplateRenderer.RenderAsync(
                   subjectTemplateStr,
                   bodyTemplateStr,
                   channel,
                   ObjectToDictionary(payload),
                   ct: ct);
    }

    public Task InvalidateTemplateCacheAsync(Guid organizationId,
                                             Guid? branchId,
                                             NotificationEventType eventType,
                                             NotificationChannel channel,
                                             CancellationToken ct = default)
    {
        var cacheKey = $"notif:tpl:{organizationId}:{branchId?.ToString() ?? "global"}:{eventType}:{channel}";

        return cache.RemoveAsync(cacheKey, ct);
    }

    private async Task<(string Subject, string Body)> GetTemplateStringsAsync(Guid organizationId,
                                                                              Guid? branchId,
                                                                              NotificationEventType eventType,
                                                                              NotificationChannel channel,
                                                                              CancellationToken ct)
    {
        if (branchId.HasValue)
        {
            var branchCacheKey = $"notif:tpl:{organizationId}:{branchId.Value}:{eventType}:{channel}";
            var branchCached = await cache.GetStringAsync(branchCacheKey, ct);

            if (!string.IsNullOrEmpty(branchCached))
            {
                var parts = branchCached.Split("|||SPLIT|||");

                if (parts.Length == 2)
                    return (parts[0], parts[1]);
            }

            var branchTpl = await dbContext.NotificationTemplates.AsNoTracking()
                                           .FirstOrDefaultAsync(
                                               t => t.OrganizationId == organizationId &&
                                                    t.BranchId == branchId.Value &&
                                                    t.EventType == eventType &&
                                                    t.Channel == channel,
                                               ct);

            if (branchTpl != null)
            {
                await CacheTemplateAsync(branchCacheKey, branchTpl.SubjectTemplate, branchTpl.BodyTemplate, ct);

                return (branchTpl.SubjectTemplate, branchTpl.BodyTemplate);
            }
        }

        var organizationCacheKey = $"notif:tpl:{organizationId}:global:{eventType}:{channel}";
        var organizationCached = await cache.GetStringAsync(organizationCacheKey, ct);

        if (!string.IsNullOrEmpty(organizationCached))
        {
            var parts = organizationCached.Split("|||SPLIT|||");

            if (parts.Length == 2)
                return (parts[0], parts[1]);
        }

        var organizationTpl = await dbContext.NotificationTemplates.AsNoTracking()
                                             .FirstOrDefaultAsync(
                                                 t => t.OrganizationId == organizationId &&
                                                      t.BranchId == null &&
                                                      t.EventType == eventType &&
                                                      t.Channel == channel,
                                                 ct);

        if (organizationTpl != null)
        {
            await CacheTemplateAsync(
                organizationCacheKey,
                organizationTpl.SubjectTemplate,
                organizationTpl.BodyTemplate,
                ct);

            return (organizationTpl.SubjectTemplate, organizationTpl.BodyTemplate);
        }

        return SystemNotificationTemplates.Get(eventType);
    }

    private async Task CacheTemplateAsync(string cacheKey, string subject, string body, CancellationToken ct)
    {
        var combined = $"{subject}|||SPLIT|||{body}";
        await cache.SetStringAsync(cacheKey, combined, _cacheOptions, ct);
    }

    private static Dictionary<string, object> ObjectToDictionary(object? obj)
    {
        var dict = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

        if (obj == null)
            return dict;

        if (obj is IReadOnlyDictionary<string, object> values)
            return new(values, StringComparer.OrdinalIgnoreCase);

        foreach (var prop in obj.GetType().GetProperties())
        {
            var value = prop.GetValue(obj);
            dict[prop.Name] = value ?? string.Empty;
        }

        return dict;
    }
}