namespace Seyal.Data;

internal static class BranchOperationalAccess
{
    public static Task<HashSet<Guid>> AllowedAsync(AppDbContext db, Guid organizationId, CancellationToken ct)
        => db.Branches.AsNoTracking().Where(b => b.OrganizationId == organizationId && b.DeletedAt == null)
             .Select(b => b.Id).ToHashSetAsync(ct);

    public static Task<bool> IsAllowedAsync(AppDbContext db, Guid organizationId, Guid branchId, CancellationToken ct)
        => db.Branches.AsNoTracking().AnyAsync(
            b => b.OrganizationId == organizationId && b.Id == branchId && b.DeletedAt == null,
            ct);
}