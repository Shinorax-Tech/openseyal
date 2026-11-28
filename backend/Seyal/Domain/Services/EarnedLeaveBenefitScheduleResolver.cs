using Seyal.Data;
using Seyal.Domain.Entities.Leave;

namespace Seyal.Domain.Services;

public sealed class EarnedLeaveBenefitScheduleResolver(AppDbContext db)
{
    public async Task<EarnedLeaveBenefitSchedule?> ResolveAsync(Guid organizationId,
                                                                Guid? branchId,
                                                                DateOnly date,
                                                                CancellationToken ct = default)
    {
        var effective = db.EarnedLeaveBenefitSchedules.AsNoTracking()
                          .Where(s => s.OrganizationId == organizationId && s.EffectiveFrom <= date);
        var organization = effective.Where(s => s.BranchId == null).OrderByDescending(s => s.EffectiveFrom).Take(1);

        if (branchId == null)
            return await organization.SingleOrDefaultAsync(ct);

        var branch = effective.Where(s => s.BranchId == branchId).OrderByDescending(s => s.EffectiveFrom).Take(1);
        var candidates = await organization.Concat(branch).ToListAsync(ct);
        var schedule = candidates.SingleOrDefault(s => s.BranchId != null);

        return schedule is { InheritOrganization: false }
                   ? schedule
                   : candidates.SingleOrDefault(s => s.BranchId == null);
    }
}