using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Seyal.Data;
using Seyal.Domain.Entities.Notifications;
using Seyal.Domain.Enums;

namespace Seyal.Features.Notifications.Services;

public interface INotificationResolverService
{
    Task<Dictionary<NotificationChannel, bool>> ResolvePreferencesAsync(Guid organizationId,
                                                                        Guid employeeId,
                                                                        Guid? branchId,
                                                                        NotificationEventType eventType,
                                                                        CancellationToken ct = default);

    Task InvalidateEmployeeCacheAsync(Guid employeeId, CancellationToken ct = default);
    Task InvalidateBranchCacheAsync(Guid branchId, CancellationToken ct = default);
}

public class NotificationResolverService(IDistributedCache cache,
                                         AppDbContext dbContext) : INotificationResolverService
{
    private static readonly DistributedCacheEntryOptions _cacheOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24)
    };

    public async Task<Dictionary<NotificationChannel, bool>> ResolvePreferencesAsync(Guid organizationId,
        Guid employeeId,
        Guid? branchId,
        NotificationEventType eventType,
        CancellationToken ct = default)
    {
        var employeePrefs = await GetEmployeePreferencesAsync(employeeId, ct);
        var branchOverrides = branchId.HasValue ? await GetBranchOverridesAsync(branchId.Value, ct) : null;

        var eventKey = eventType.ToString();
        var result = new Dictionary<NotificationChannel, bool>();

        var branchDict = branchOverrides?.Preferences ?? new Dictionary<string, ChannelPreferences>();
        var empDict = employeePrefs.Preferences;

        foreach (var channel in Enum.GetValues<NotificationChannel>())
        {
            // Check Branch Override (Branch can only force disable, not force enable against user will)
            if (branchDict.TryGetValue(eventKey, out var bPref))
            {
                var branchAllows = GetChannelPreference(bPref, channel);

                if (!branchAllows)
                {
                    result[channel] = false;

                    continue;
                }
            }

            // Check Employee Preference
            if (empDict.TryGetValue(eventKey, out var ePref))
            {
                result[channel] = GetChannelPreference(ePref, channel);

                continue;
            }

            // System Default (Opt-in)
            result[channel] = true;
        }

        return result;
    }

    public Task InvalidateEmployeeCacheAsync(Guid employeeId, CancellationToken ct = default)
        => cache.RemoveAsync($"notif:pref:v2:emp:{employeeId}", ct);

    public Task InvalidateBranchCacheAsync(Guid branchId, CancellationToken ct = default)
        => cache.RemoveAsync($"notif:pref:v2:branch:{branchId}", ct);

    private static bool GetChannelPreference(ChannelPreferences preferences, NotificationChannel channel)
        => channel switch
        {
            NotificationChannel.Email => preferences.Email,
            NotificationChannel.PushApi => preferences.PushApi,
            NotificationChannel.Sms => preferences.Sms,
            NotificationChannel.WhatsApp => preferences.WhatsApp,
            NotificationChannel.InApp => preferences.InApp,
            _ => false
        };

    private async Task<NotificationPreferences> GetEmployeePreferencesAsync(Guid employeeId, CancellationToken ct)
    {
        var cacheKey = $"notif:pref:v2:emp:{employeeId}";
        var cached = await cache.GetStringAsync(cacheKey, ct);

        if (!string.IsNullOrEmpty(cached))
            return JsonSerializer.Deserialize<NotificationPreferences>(cached) ?? new NotificationPreferences();

        var prefs = await dbContext.Employees
                                   .AsNoTracking()
                                   .Where(e => e.Id == employeeId)
                                   .Select(e => e.NotificationPreferences)
                                   .FirstOrDefaultAsync(ct) ??
                    new NotificationPreferences();

        await cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(prefs), _cacheOptions, ct);

        return prefs;
    }

    private async Task<NotificationPreferences> GetBranchOverridesAsync(Guid branchId, CancellationToken ct)
    {
        var cacheKey = $"notif:pref:v2:branch:{branchId}";
        var cached = await cache.GetStringAsync(cacheKey, ct);

        if (!string.IsNullOrEmpty(cached))
            return JsonSerializer.Deserialize<NotificationPreferences>(cached) ?? new NotificationPreferences();

        var overrides = await dbContext.Branches
                                       .AsNoTracking()
                                       .Where(b => b.Id == branchId)
                                       .Select(b => b.NotificationOverrides)
                                       .FirstOrDefaultAsync(ct) ??
                        new NotificationPreferences();

        await cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(overrides), _cacheOptions, ct);

        return overrides;
    }
}