using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Leave;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

internal static class EarnedLeaveCoverageReads
{
    public static IQueryable<EarnedLeaveCoverage> VisibleVersions(AppDbContext db, ICurrentUserService user)
    {
        var readableAssignments = db.EmployeeAssignments.IgnoreQueryFilters(["SoftDelete"])
                                    .Where(a => a.CancelledAt == null)
                                    .ApplyBranchScope(
                                        user,
                                        AppPermissions.LeavesRead,
                                        a => a.BranchId,
                                        department: a => a.DepartmentId);

        return db.EarnedLeaveCoverages.AsNoTracking().AuthorizeScope(user, AppPermissions.LeavesRead)
                 .Where(c => c.BranchId == null ||
                             c.EmployeeId == null ||
                             readableAssignments.Any(a => a.EmployeeId == c.EmployeeId &&
                                                          a.BranchId == c.BranchId &&
                                                          a.EffectiveFrom <= c.EffectiveFrom &&
                                                          (a.EffectiveTo == null || c.EffectiveFrom < a.EffectiveTo)));
    }
}