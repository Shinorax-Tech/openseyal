using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Services;

public interface IAttendanceTimesheetSyncService
{
    /// <summary>Reconciles a tracked daily sheet. The caller owns saving, authorization and the transaction.</summary>
    Task<TimeSheet> RecalculateDailyTimesheetAsync(Guid organizationId,
                                                   Guid employeeId,
                                                   DateOnly date,
                                                   CancellationToken ct = default);
}

public sealed class AttendanceTimesheetSyncService(AppDbContext db,
                                                   IEmployeeAssignmentService assignments,
                                                   ITimesheetEvaluationService evaluator)
    : IAttendanceTimesheetSyncService
{
    public async Task<TimeSheet> RecalculateDailyTimesheetAsync(Guid organizationId,
                                                                Guid employeeId,
                                                                DateOnly date,
                                                                CancellationToken ct = default)
    {
        if (db.CurrentOrganizationId != organizationId)
            throw new ApiException(409, "Timesheet recalculation requires the active organization.");

        var assignment = await assignments.ResolveAsync(organizationId, employeeId, date, ct) ??
                         throw new ApiException(409, "The dated employee assignment is unavailable.");
        var profile = assignment.WorkWeekProfile;

        if (profile == null && assignment.Branch.WorkWeekProfileId.HasValue)
        {
            profile = await db.WorkWeekProfiles.SingleOrDefaultAsync(
                          p => p.OrganizationId == organizationId && p.Id == assignment.Branch.WorkWeekProfileId,
                          ct);
        }

        // Queries alone miss additions/restores and still include pending deletes. Overlay by identity,
        // including changed rows that no longer belong to this date.
        db.ChangeTracker.DetectChanges();
        var trackedSessions = db.ChangeTracker.Entries<AttendanceSession>()
                                .Where(e
                                    => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted &&
                                       e.Entity.OrganizationId == organizationId &&
                                       e.Entity.EmployeeId == employeeId)
                                .ToArray();
        var sessions = (await db.AttendanceSessions.AsNoTracking()
                                .Where(s => s.OrganizationId == organizationId &&
                                            s.EmployeeId == employeeId &&
                                            s.Date == date)
                                .ToListAsync(ct)).ToDictionary(s => s.Id);

        foreach (var entry in trackedSessions)
        {
            sessions.Remove(entry.Entity.Id);
            if (entry.State != EntityState.Deleted && entry.Entity.DeletedAt == null && entry.Entity.Date == date)
                sessions[entry.Entity.Id] = entry.Entity;
        }
        var minutes = AttendanceSessionTimeCalculator.CalculateUnionMinutes(sessions.Values);
        var earliest = sessions.Values.OrderBy(s => s.CheckIn).ThenBy(s => s.Id).FirstOrDefault();
        TimeOnly? first = earliest == null
                              ? null
                              : TimeOnly.FromDateTime(
                                  TimeZoneInfo.ConvertTimeFromUtc(
                                      DateTime.SpecifyKind(earliest.CheckIn, DateTimeKind.Utc),
                                      TimeZoneInfo.FindSystemTimeZoneById(earliest.Timezone)));

        var holidays = await db.PublicHolidays.AsNoTracking()
                               .Where(h => h.OrganizationId == organizationId &&
                                           h.Date == date &&
                                           (h.BranchId == null || h.BranchId == assignment.BranchId))
                               .ToListAsync(ct);
        var requests = (await db.WfhRequests.AsNoTracking()
                                .Where(r => r.OrganizationId == organizationId &&
                                            r.EmployeeId == employeeId &&
                                            r.StartDate <= date &&
                                            r.EndDate >= date)
                                .ToListAsync(ct)).ToDictionary(r => r.Id);

        foreach (var entry in db.ChangeTracker.Entries<WfhRequest>()
                                .Where(e
                                    => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted &&
                                       e.Entity.OrganizationId == organizationId &&
                                       e.Entity.EmployeeId == employeeId))
        {
            requests.Remove(entry.Entity.Id);
            if (entry.State != EntityState.Deleted &&
                entry.Entity.DeletedAt == null &&
                entry.Entity.StartDate <= date &&
                entry.Entity.EndDate >= date)
                requests[entry.Entity.Id] = entry.Entity;
        }
        var approvedWfh = requests.Values.Any(r => r.Status == RequestStatus.Approved);

        var sheet = db.TimeSheets.Local.SingleOrDefault(t => t.OrganizationId == organizationId &&
                                                             t.EmployeeId == employeeId &&
                                                             t.Date == date) ??
                    await db.TimeSheets.IgnoreQueryFilters(["SoftDelete"])
                            .SingleOrDefaultAsync(
                                t => t.OrganizationId == organizationId &&
                                     t.EmployeeId == employeeId &&
                                     t.Date == date,
                                ct);

        if (sheet == null)
        {
            sheet = new()
            {
                OrganizationId = organizationId, EmployeeId = employeeId, Date = date, BranchId = assignment.BranchId
            };
            db.TimeSheets.Add(sheet);
        }
        sheet.DeletedAt = null;
        sheet.HoursWorked = Math.Round(minutes / 60m, 2);
        sheet.Status = evaluator.EvaluateDailyStatus(
            date,
            minutes,
            first,
            profile,
            holidays,
            assignment.Shift,
            approvedWfh);

        return sheet;
    }
}