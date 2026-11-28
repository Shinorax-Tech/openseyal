using System.Collections.Frozen;
using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Seyal.Data;
using Seyal.Domain.Constants;

namespace Seyal.Infrastructure.Authentication;

public interface IPermissionCacheService
{
    Task<HashSet<string>> GetUserPermissionsAsync(Guid organizationId, Guid userId, CancellationToken ct = default);

    Task<IReadOnlyDictionary<string, UserPermissionScope>> GetUserScopesAsync(Guid organizationId,
                                                                              Guid userId,
                                                                              CancellationToken ct = default);

    Task InvalidateUserPermissionsAsync(Guid organizationId, Guid userId, CancellationToken ct = default);
}

public class PermissionCacheService(IDistributedCache cache, AppDbContext dbContext) : IPermissionCacheService
{
    public async Task<HashSet<string>> GetUserPermissionsAsync(Guid organizationId,
                                                               Guid userId,
                                                               CancellationToken ct = default)
        => (await GetUserScopesAsync(organizationId, userId, ct)).Keys.ToHashSet(StringComparer.Ordinal);

    public async Task<IReadOnlyDictionary<string, UserPermissionScope>> GetUserScopesAsync(Guid organizationId,
        Guid userId,
        CancellationToken ct = default)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var revision = attempt == 0 &&
                           dbContext.AuthorizationSnapshots.TryGetValue((organizationId, userId), out var snapshot)
                               ? new(snapshot.User, snapshot.Organization)
                               : await ReadRevisionAsync(organizationId, userId, ct);

            if (revision is null)
                return FrozenDictionary<string, UserPermissionScope>.Empty;

            var key =
                $"permission-scopes:v1:organization:{organizationId}:revision:{revision.Organization}:user:{userId}:revision:{revision.User}";

            try
            {
                var json = dbContext.Database.CurrentTransaction == null ? await cache.GetStringAsync(key, ct) : null;

                if (json is not null)
                {
                    var values = JsonSerializer.Deserialize<PermissionScopeClaim[]>(json);

                    if (values is not null && values.All(v => AppPermissions.All.Contains(v.Permission)))
                        return ToScopes(values);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Cache failure is a database fallback, never an authorization fallback.
            }

            var grants = await dbContext.UserRoles.IgnoreQueryFilters(["Organization"]).AsNoTracking()
                                        .Where(ur => ur.UserId == userId &&
                                                     ur.OrganizationId == organizationId &&
                                                     ur.User.OrganizationId == organizationId &&
                                                     ur.User.DeletedAt == null &&
                                                     ur.Role.OrganizationId == organizationId &&
                                                     ur.Role.DeletedAt == null &&
                                                     (ur.BranchId == null || ur.Branch!.DeletedAt == null) &&
                                                     (ur.DepartmentId == null || ur.Department!.DeletedAt == null))
                                        .SelectMany(ur
                                            => ur.Role.Permissions.Select(p => new
                                            {
                                                p.PermissionName, ur.BranchId, ur.DepartmentId, ur.DirectReportsOnly
                                            }))
                                        .ToListAsync(ct);
            var claims = grants.GroupBy(g => g.PermissionName)
                               .Where(g => AppPermissions.All.Contains(g.Key))
                               .Select(g => new PermissionScopeClaim(
                                   g.Key,
                                   g.Any(x => x.BranchId == null && x.DepartmentId == null && !x.DirectReportsOnly),
                                   g.Where(x => x.BranchId.HasValue && x.DepartmentId == null && !x.DirectReportsOnly)
                                    .Select(x => x.BranchId!.Value).Distinct()
                                    .ToArray(),
                                   g.Where(x => x.DepartmentId.HasValue).Select(x => x.DepartmentId!.Value).Distinct()
                                    .ToArray(),
                                   g.Any(x => x.DirectReportsOnly)))
                               .ToArray();

            if (revision != await ReadRevisionAsync(organizationId, userId, ct))
                continue;

            try
            {
                if (dbContext.Database.CurrentTransaction == null)
                {
                    await cache.SetStringAsync(
                        key,
                        JsonSerializer.Serialize(claims),
                        new()
                        {
                            AbsoluteExpirationRelativeToNow =
                                claims.Length > 0 ? TimeSpan.FromHours(12) : TimeSpan.FromSeconds(30)
                        },
                        ct);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { }

            return ToScopes(claims);
        }

        // Continuous authorization churn fails closed rather than returning an unstable grant set.
        return FrozenDictionary<string, UserPermissionScope>.Empty;
    }

    public async Task InvalidateUserPermissionsAsync(Guid organizationId, Guid userId, CancellationToken ct = default)
    {
        dbContext.AuthorizationSnapshots.Remove((organizationId, userId));

        // Explicit invalidation also handles callers outside the tracked role mutation path.
        await dbContext.Users.Where(u => u.Id == userId && u.OrganizationId == organizationId)
                       .ExecuteUpdateAsync(
                           s => s.SetProperty(u => u.AuthorizationRevision, u => u.AuthorizationRevision + 1),
                           ct);
    }

    private Task<AuthorizationVersion?> ReadRevisionAsync(Guid organizationId, Guid userId, CancellationToken ct)
        => dbContext.Users.AsNoTracking()
                    .Where(u => u.Id == userId && u.OrganizationId == organizationId && u.DeletedAt == null)
                    .Join(
                        dbContext.Organizations.AsNoTracking().Where(c => c.Id == organizationId),
                        u => u.OrganizationId,
                        c => c.Id,
                        (u, c) => new AuthorizationVersion(u.AuthorizationRevision, c.AuthorizationRevision))
                    .SingleOrDefaultAsync(ct);

    private static IReadOnlyDictionary<string, UserPermissionScope> ToScopes(PermissionScopeClaim[] values)
        => PermissionScopes.Merge(values);

    private sealed record AuthorizationVersion(long User, long Organization);
}