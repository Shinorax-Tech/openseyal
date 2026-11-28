using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Leave;

namespace Seyal.Domain.Services;

public sealed class EarnedLeaveCoverageResolver(AppDbContext db)
{
    public async Task<EarnedLeaveCoverage?> ResolveAsync(Guid organizationId,
                                                         Guid? branchId,
                                                         DateOnly date,
                                                         CancellationToken ct = default)
    {
        var effective = db.EarnedLeaveCoverages.AsNoTracking()
                          .Where(c => c.OrganizationId == organizationId &&
                                      c.EffectiveFrom <= date &&
                                      c.EmployeeId == null &&
                                      c.DesignationId == null);
        var organizationSelection = effective.Where(c => c.BranchId == null)
                                             .OrderByDescending(c => c.EffectiveFrom).Take(1);

        if (branchId == null)
            return await organizationSelection.SingleOrDefaultAsync(ct);

        var branchSelection = effective.Where(c => c.BranchId == branchId)
                                       .OrderByDescending(c => c.EffectiveFrom).Take(1);
        var candidates = await organizationSelection.Concat(branchSelection).ToListAsync(ct);
        var branch = candidates.SingleOrDefault(c => c.BranchId != null);

        return branch is { Regime: not EarnedLeaveRegime.InheritOrganization }
                   ? branch
                   : candidates.SingleOrDefault(c => c.BranchId == null);
    }

    public async Task<EarnedLeaveCoverage?> ResolveEmployeeAsync(EmployeeAssignment assignment,
                                                                 DateOnly date,
                                                                 CancellationToken ct = default)
    {
        var effective = db.EarnedLeaveCoverages.AsNoTracking()
                          .Where(c => c.OrganizationId == assignment.OrganizationId &&
                                      c.EffectiveFrom <= date &&
                                      (c.BranchId == null || c.BranchId == assignment.BranchId));
        var employee = await ResolveOverrideAsync(effective.Where(c => c.EmployeeId == assignment.EmployeeId), ct);

        if (employee != null)
            return employee;

        if (assignment.DesignationId is { } designationId)
        {
            var designation = await ResolveOverrideAsync(effective.Where(c => c.DesignationId == designationId), ct);

            if (designation != null)
                return designation;
        }

        return await ResolveAsync(assignment.OrganizationId, assignment.BranchId, date, ct);
    }

    private static async Task<EarnedLeaveCoverage?> ResolveOverrideAsync(IQueryable<EarnedLeaveCoverage> effective,
                                                                         CancellationToken ct)
    {
        var local = effective.Where(c => c.BranchId != null).OrderByDescending(c => c.EffectiveFrom).Take(1);
        var global = effective.Where(c => c.BranchId == null).OrderByDescending(c => c.EffectiveFrom).Take(1);

        return (await local.Concat(global).ToListAsync(ct)).OrderByDescending(c => c.BranchId.HasValue)
                                                           .FirstOrDefault(c
                                                               => c.Regime != EarnedLeaveRegime.InheritEstablishment);
    }
}