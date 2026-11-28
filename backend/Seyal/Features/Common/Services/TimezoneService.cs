using Microsoft.Extensions.Caching.Distributed;
using Seyal.Data;

namespace Seyal.Features.Common.Services;

public interface ITimezoneService
{
    Task<TimeZoneInfo> GetEffectiveTimezoneAsync(Guid organizationId, Guid? branchId, CancellationToken ct = default);

    Task UpdateBranchTimezoneCacheAsync(Guid organizationId,
                                        Guid branchId,
                                        string? timezone,
                                        bool isHq,
                                        CancellationToken ct = default);

    Task ClearBranchTimezoneCacheAsync(Guid organizationId, Guid branchId, bool wasHq, CancellationToken ct = default);
}

public class TimezoneService(IDistributedCache cache, AppDbContext dbContext) : ITimezoneService
{
    private const string NoneMarker = "NONE";

    private static readonly DistributedCacheEntryOptions _cacheOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(7)
    };

    public async Task<TimeZoneInfo> GetEffectiveTimezoneAsync(Guid organizationId,
                                                              Guid? branchId,
                                                              CancellationToken ct = default)
    {
        if (branchId.HasValue)
        {
            var branchKey = GetBranchKey(organizationId, branchId.Value);
            var timezone = await cache.GetStringAsync(branchKey, ct);

            if (timezone == null)
            {
                timezone = await dbContext.Branches.IgnoreQueryFilters(["SoftDelete"]).AsNoTracking()
                                          .Where(b => b.OrganizationId == organizationId && b.Id == branchId.Value)
                                          .Select(b => b.Timezone).SingleOrDefaultAsync(ct);
                await UpdateBranchTimezoneCacheAsync(organizationId, branchId.Value, timezone, false, ct);
            }

            if (!string.IsNullOrWhiteSpace(timezone) && timezone != NoneMarker)
                return GetTimeZoneInfo(timezone);
        }
        var organizationTimezone = await dbContext.Organizations.AsNoTracking().Where(c => c.Id == organizationId)
                                                  .Select(c => c.Timezone).SingleAsync(ct);

        return GetTimeZoneInfo(organizationTimezone);
    }

    public async Task UpdateBranchTimezoneCacheAsync(Guid organizationId,
                                                     Guid branchId,
                                                     string? timezone,
                                                     bool isHq,
                                                     CancellationToken ct = default)
    {
        var tzValue = string.IsNullOrWhiteSpace(timezone) ? NoneMarker : timezone;

        await cache.SetStringAsync(GetBranchKey(organizationId, branchId), tzValue, _cacheOptions, ct);
    }

    public async Task ClearBranchTimezoneCacheAsync(Guid organizationId,
                                                    Guid branchId,
                                                    bool wasHq,
                                                    CancellationToken ct = default)
    {
        await cache.RemoveAsync(GetBranchKey(organizationId, branchId), ct);
    }

    private static string GetBranchKey(Guid organizationId, Guid branchId)
        => $"tz:organization:{organizationId}:branch:{branchId}";

    private static TimeZoneInfo GetTimeZoneInfo(string timezoneId)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timezoneId);
        }
        catch
        {
            return TimeZoneInfo.Utc;
        }
    }
}