using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common.Services;

namespace Seyal.Features.Attendance.Wfh;

public static class WfhRules
{
    public static Task<WfhPolicy?> PolicyAsync(AppDbContext db, Guid? branchId, CancellationToken ct)
        => db.WfhPolicies.AsNoTracking()
             .Where(p => p.BranchId == branchId || p.BranchId == null)
             .OrderByDescending(p => p.BranchId != null)
             .FirstOrDefaultAsync(ct);

    public static WfhAllocationPeriod EffectivePeriod(WfhPolicy policy, DateOnly date)
        => policy.Period;

    public static decimal EffectiveAllottedDays(WfhPolicy policy, DateOnly date)
        => policy.AllottedDays;

    public static (DateOnly Start, DateOnly End) Bounds(WfhAllocationPeriod period, DateOnly date, int resetMonth = 1)
    {
        if (period == WfhAllocationPeriod.Monthly)
        {
            return (new(date.Year, date.Month, 1),
                    new(date.Year, date.Month, DateTime.DaysInMonth(date.Year, date.Month)));
        }

        var start = new DateOnly(date.Month < resetMonth ? date.Year - 1 : date.Year, resetMonth, 1);

        return (start, start.AddYears(1).AddDays(-1));
    }

    public static async Task<WfhBalance> EnsureBalanceAsync(AppDbContext db,
                                                            Guid organizationId,
                                                            Guid employeeId,
                                                            WfhPolicy policy,
                                                            DateOnly date,
                                                            DateOnly today,
                                                            CancellationToken ct)
    {
        var period = EffectivePeriod(policy, date);
        var (start, end) = Bounds(period, date, policy.ResetMonth);
        var balance = db.WfhBalances.Local.FirstOrDefault(b => b.EmployeeId == employeeId &&
                                                               b.PeriodStart == start &&
                                                               b.PeriodEnd == end &&
                                                               b.DeletedAt == null);
        balance ??= await db.WfhBalances.FirstOrDefaultAsync(
                        b => b.EmployeeId == employeeId &&
                             b.PeriodStart == start &&
                             b.PeriodEnd == end,
                        ct);

        if (balance != null)
        {
            var (currentPeriodStart, _) = Bounds(period, today, policy.ResetMonth);
            if (start >= currentPeriodStart)
                balance.AllottedDays = EffectiveAllottedDays(policy, date);

            return balance;
        }

        balance = new()
        {
            OrganizationId = organizationId, EmployeeId = employeeId, Period = period,
            PeriodStart = start, PeriodEnd = end, AllottedDays = EffectiveAllottedDays(policy, date)
        };
        db.WfhBalances.Add(balance);

        return balance;
    }

    public static Task<HashSet<Guid>> ApprovedEmployeeIdsAsync(AppDbContext db, DateOnly date, CancellationToken ct)
        => db.WfhRequests.AsNoTracking().Where(r => r.StartDate <= date &&
                                                    r.EndDate >= date &&
                                                    r.Status == RequestStatus.Approved)
             .Select(r => r.EmployeeId).ToHashSetAsync(ct);

    public static async Task<DateOnly> TodayAsync(ITimezoneService timezone,
                                                  TimeProvider clock,
                                                  Guid organizationId,
                                                  Guid? branchId,
                                                  CancellationToken ct)
    {
        var tz = await timezone.GetEffectiveTimezoneAsync(organizationId, branchId, ct);

        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(clock.GetUtcNow().UtcDateTime, tz));
    }

    public static bool IsWorkingDate(DateOnly date, WorkWeekProfile? profile, IEnumerable<PublicHoliday> holidays)
    {
        if (holidays.Any(h => h.Date == date && h.Type == PublicHolidayType.Mandatory))
            return false;

        var p = profile ?? new WorkWeekProfile();
        var occurrences = p.GetWorkingOccurrences(date.DayOfWeek);

        return occurrences.Contains((date.Day - 1) / 7 + 1);
    }
}