using Seyal.Data;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Services.Payroll;

/// <summary>Loads dated overtime inputs without persisting adjustments or leave credits.</summary>
public sealed class PayrollOvertimeContextLoader(AppDbContext db)
{
    public async Task<List<OvertimeCalculationContext>> LoadAsync(List<Guid> employeeIds,
                                                                  DateOnly from,
                                                                  DateOnly to,
                                                                  CancellationToken ct)
    {
        // Retain disabled branch overrides: they suppress an enabled organization default.
        var policies = await db.OvertimePolicies.AsNoTracking().ToListAsync(ct);

        if (!policies.Any(p => p.IsEnabled && p.CompensationType != OvertimeCompensationType.TimeOffInLieu))
            return [];

        // Earlier dates consume the same calendar month's allowance in a partial-period run.
        var monthStart = new DateOnly(from.Year, from.Month, 1);
        var sheets = await db.TimeSheets.AsNoTracking()
                             .Where(t => employeeIds.Contains(t.EmployeeId) &&
                                         t.Date >= monthStart &&
                                         t.Date <= to &&
                                         t.HoursObserved != null &&
                                         (t.Status == AttendanceStatus.Present ||
                                          t.Status == AttendanceStatus.WorkFromHome))
                             .OrderBy(t => t.Date).ToListAsync(ct);
        var assignments = await db.EmployeeAssignments.AsNoTracking()
                                  .Include(a => a.WorkWeekProfile)
                                  .Include(a => a.Branch).ThenInclude(b => b.WorkWeekProfile)
                                  .Where(a => employeeIds.Contains(a.EmployeeId) &&
                                              a.CancelledAt == null &&
                                              a.EffectiveFrom <= to &&
                                              (a.EffectiveTo == null || a.EffectiveTo > monthStart))
                                  .ToListAsync(ct);
        var attendancePolicies = await db.AttendancePolicies.AsNoTracking().ToListAsync(ct);
        var holidays = await db.PublicHolidays.AsNoTracking()
                               .Where(h => h.Date >= monthStart && h.Date <= to).ToListAsync(ct);
        var result = new List<OvertimeCalculationContext>();

        foreach (var sheet in sheets)
        {
            var policy = policies.SingleOrDefault(p => p.BranchId == sheet.BranchId) ??
                         policies.SingleOrDefault(p => p.BranchId == null);

            if (policy == null ||
                !policy.IsEnabled ||
                policy.CompensationType == OvertimeCompensationType.TimeOffInLieu)
                continue;

            var assignment = assignments.SingleOrDefault(a => a.EmployeeId == sheet.EmployeeId &&
                                                              a.EffectiveFrom <= sheet.Date &&
                                                              (a.EffectiveTo == null || a.EffectiveTo > sheet.Date));

            if (assignment == null || assignment.BranchId != sheet.BranchId)
                throw new ApiException(409, "Overtime requires a matching dated employee assignment.");

            var attendance = attendancePolicies.SingleOrDefault(p => p.BranchId == sheet.BranchId) ??
                             attendancePolicies.SingleOrDefault(p => p.BranchId == null);

            if (attendance == null || attendance.FullDayHours <= 0)
            {
                throw new ApiException(
                    409,
                    "Monetary overtime requires an attendance policy with positive full-day hours.");
            }

            result.Add(
                new()
                {
                    OrganizationId = sheet.OrganizationId, EmployeeId = sheet.EmployeeId,
                    PeriodStart = from, PeriodEnd = to, OvertimePolicy = policy, AttendancePolicy = attendance,
                    WorkWeekProfile = assignment.WorkWeekProfile ?? assignment.Branch.WorkWeekProfile,
                    PublicHolidays = holidays.Where(h => h.BranchId == null || h.BranchId == sheet.BranchId).ToList(),
                    TimeSheets = [sheet]
                });
        }

        return result;
    }
}