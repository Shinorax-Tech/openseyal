using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Wfh;

namespace Seyal.Domain.Services;

public class RequestDayAllocationService(AppDbContext db, ILeaveCalculationEngine leave)
{
    public async Task<List<RequestDayAllocation>> CalculateAsync(Guid organizationId,
                                                                 Guid employeeId,
                                                                 DateOnly from,
                                                                 DateOnly to,
                                                                 bool halfDay,
                                                                 LeaveType? type,
                                                                 CancellationToken ct,
                                                                 LeaveCalculationResult? summary = null)
    {
        if (to < from || to.DayNumber - from.DayNumber > 366)
            throw new ApiException(400, "Request range must contain at most 367 dates.");

        var history = await db.EmployeeAssignments.IgnoreQueryFilters(["SoftDelete"]).AsNoTracking()
                              .Include(a => a.Branch).ThenInclude(b => b.WorkWeekProfile)
                              .Include(a => a.WorkWeekProfile).Where(a => a.EmployeeId == employeeId &&
                                                                          a.CancelledAt == null &&
                                                                          a.EffectiveFrom <= to &&
                                                                          (a.EffectiveTo == null ||
                                                                           a.EffectiveTo > from)).ToListAsync(ct);
        var holidays =
            await db.PublicHolidays.AsNoTracking().Where(h => h.Date >= from && h.Date <= to).ToListAsync(ct);
        var result = new List<RequestDayAllocation>();

        for (var date = from; date <= to; date = date.AddDays(1))
        {
            var assignment =
                history.SingleOrDefault(a
                    => a.EffectiveFrom <= date && (a.EffectiveTo == null || date < a.EffectiveTo)) ??
                throw new ApiException(409, "An assignment is required for every request date.");
            var applicable = holidays.Where(h => h.BranchId == null || h.BranchId == assignment.BranchId).ToArray();
            var profile = assignment.WorkWeekProfile ?? assignment.Branch.WorkWeekProfile ?? new WorkWeekProfile();
            decimal days;

            if (type.HasValue)
            {
                var calculation = leave.CalculateLeaveCost(date, date, type.Value, halfDay, profile, applicable);
                days = calculation.TotalDeductibleDays;

                if (summary != null)
                {
                    summary.TotalDeductibleDays += days;
                    summary.Days.AddRange(calculation.Days);
                    summary.AppliedHolidays.AddRange(calculation.AppliedHolidays);
                    summary.RestDaysSkipped += calculation.RestDaysSkipped;
                }
            }
            else
            {
                var policy = await WfhRules.PolicyAsync(db, assignment.BranchId, ct);

                if (policy == null || !policy.IsEnabled || (halfDay && !policy.AllowHalfDay))
                {
                    throw new ApiException(
                        409,
                        "WFH is unavailable in the effective branch on one or more dates.");
                }

                days = WfhRules.IsWorkingDate(date, profile, applicable) ? halfDay ? .5m : 1m : 0m;
            }
            result.Add(
                new()
                {
                    OrganizationId = organizationId, EmployeeId = employeeId, BranchId = assignment.BranchId,
                    BranchName = assignment.Branch.Name, Date = date, Days = days
                });
        }

        return result;
    }
}