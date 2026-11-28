using Seyal.Domain.Entities;

namespace Seyal.Data;

/// <summary>Organization relationships must agree independently of the caller's permissions.</summary>
internal static class OrganizationRelationshipIntegrity
{
    internal static async Task ValidateAsync(AppDbContext db, CancellationToken ct)
    {
        foreach (var entry in db.ChangeTracker.Entries<UserRole>()
                                .Where(e => e.State is EntityState.Added or EntityState.Modified))
        {
            var grant = entry.Entity;

            if (grant.DepartmentId is not { } departmentId)
                continue;

            var tracked =
                db.Departments.Local.FirstOrDefault(d
                    => d.Id == departmentId && d.OrganizationId == grant.OrganizationId);
            var matches = tracked != null
                              ? tracked.BranchId == grant.BranchId
                              : await db.Departments.AnyAsync(
                                    d => d.Id == departmentId && d.BranchId == grant.BranchId,
                                    ct);

            if (!matches)
                throw new ApiException(400, "Role department must belong to its branch.");
        }
    }
}