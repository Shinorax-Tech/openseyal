using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Common.Services;

namespace Seyal.Features.Attendance.Regularizations;

internal static class RegularizationRules
{
    public static async Task<TimeZoneInfo> CheckEligibilityAsync(AppDbContext db,
                                                                 ITimezoneService timezone,
                                                                 TimeProvider clock,
                                                                 Guid organizationId,
                                                                 Guid branchId,
                                                                 DateOnly date,
                                                                 CancellationToken ct)
    {
        var zone = await timezone.GetEffectiveTimezoneAsync(organizationId, branchId, ct);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zone).DateTime);

        if (date > today)
            throw new ApiException(400, "Date cannot be in the future.");
        if (today.DayNumber - date.DayNumber > 2)
            throw new ApiException(409, "The regularization submission window has expired.");

        await CheckPolicyAsync(db, branchId, ct);

        return zone;
    }

    public static async Task CheckPolicyAsync(AppDbContext db, Guid branchId, CancellationToken ct)
    {
        var policy = await db.AttendancePolicies.AsNoTracking()
                             .Where(p => p.BranchId == branchId || p.BranchId == null)
                             .OrderByDescending(p => p.BranchId != null).FirstOrDefaultAsync(ct);

        if (policy?.AllowEmployeeRegularization != true)
            throw new ApiException(409, "Employee regularization is disabled for this branch.");
    }

    public static DateTime ToUtc(DateTime local, TimeZoneInfo zone)
    {
        if (local.Kind != DateTimeKind.Unspecified || zone.IsInvalidTime(local) || zone.IsAmbiguousTime(local))
        {
            throw new ApiException(
                400,
                "Punch times must be unambiguous branch-local times without an offset.");
        }

        return TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }

    public static async Task CheckOverlapAsync(AppDbContext db,
                                               Guid employeeId,
                                               Guid? sessionId,
                                               DateTime checkIn,
                                               DateTime? checkOut,
                                               Guid? requestId,
                                               bool pendingRequests,
                                               CancellationToken ct)
    {
        if (await db.AttendanceSessions.AnyAsync(
                s => s.EmployeeId == employeeId &&
                     s.Id != sessionId &&
                     (checkOut == null || s.CheckIn < checkOut) &&
                     (s.CheckOut == null || s.CheckOut > checkIn),
                ct))
            throw new ApiException(409, "The proposed punch overlaps an existing session.");
        if (pendingRequests &&
            await db.AttendanceRegularizationRequests.AnyAsync(
                r =>
                    r.EmployeeId == employeeId &&
                    r.Id != requestId &&
                    r.Status == RequestStatus.Pending &&
                    ((sessionId != null && r.SessionId == sessionId) ||
                     ((checkOut == null || r.CheckIn < checkOut) && (r.CheckOut == null || r.CheckOut > checkIn))),
                ct))
            throw new ApiException(409, "A pending regularization already targets this session or interval.");
    }
}