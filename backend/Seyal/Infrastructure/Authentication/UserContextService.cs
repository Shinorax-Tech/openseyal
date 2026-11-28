using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Seyal.Data;

namespace Seyal.Infrastructure.Authentication;

public record UserContext(Guid UserId,
                          Guid? OrganizationId,
                          Guid? EmployeeId);

public interface IUserContextService
{
    Task<UserContext?> GetUserContextAsync(string clerkId, CancellationToken ct = default);
    Task InvalidateUserContextAsync(string clerkId, CancellationToken ct = default);
}

public class UserContextService(IDistributedCache cache, AppDbContext dbContext) : IUserContextService
{
    public async Task<UserContext?> GetUserContextAsync(string clerkId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(clerkId))
            return null;

        // Identity and membership must be authoritative for every request. A stale cached
        // employee ID would otherwise retain self access after a membership change.
        var row = await dbContext.Users
                                 .AsNoTracking()
                                 .IgnoreQueryFilters()
                                 .Where(u => u.ClerkId == clerkId && u.DeletedAt == null)
                                 .Select(u => new
                                 {
                                     u.Id,
                                     u.OrganizationId,
                                     u.AuthorizationRevision,
                                     OrganizationRevision = u.Organization != null && u.Organization.DeletedAt == null
                                                                ? (long?)u.Organization.AuthorizationRevision
                                                                : null,
                                     EmployeeId = u.Organization != null &&
                                                  u.Organization.DeletedAt == null &&
                                                  u.Employee != null &&
                                                  u.Employee.DeletedAt == null &&
                                                  u.Employee.OrganizationId == u.OrganizationId
                                                      ? (Guid?)u.Employee.Id
                                                      : null
                                 })
                                 .FirstOrDefaultAsync(ct);
        var user = row == null ? null : new UserContext(row.Id, row.OrganizationId, row.EmployeeId);
        if (row?.OrganizationId is { } organizationId && row.OrganizationRevision is { } organizationRevision)
            dbContext.AuthorizationSnapshots[(organizationId, row.Id)] =
                (row.AuthorizationRevision, organizationRevision);

        // Redis is only a read optimization for downstream consumers. Its availability
        // or contents cannot override the database identity above.
        var cacheKey = GetCacheKey(clerkId);

        try
        {
            var cachedData = await cache.GetStringAsync(cacheKey, ct);
            UserContext? cached = null;

            if (!string.IsNullOrEmpty(cachedData))
            {
                try { cached = JsonSerializer.Deserialize<UserContext>(cachedData); }
                catch (JsonException)
                {
                    /* Replace corrupt cache entries with the SQL identity below. */
                }
            }

            if (user == null)
            {
                if (cachedData != null)
                    await cache.RemoveAsync(cacheKey, ct);
            }
            else if (cached != user)
            {
                await cache.SetStringAsync(
                    cacheKey,
                    JsonSerializer.Serialize(user),
                    new()
                    {
                        AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1)
                    },
                    ct);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { }

        return user;
    }

    public async Task InvalidateUserContextAsync(string clerkId, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(clerkId))
        {
            try { await cache.RemoveAsync(GetCacheKey(clerkId), ct); }
            catch (Exception ex) when (ex is not OperationCanceledException) { }
        }
    }

    private static string GetCacheKey(string clerkId)
        => $"user:context:{clerkId}";
}