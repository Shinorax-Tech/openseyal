using System.Security.Claims;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Sessions;

internal static class SessionAccess
{
    public static IQueryable<AttendanceSession> Managed(this IQueryable<AttendanceSession> query,
                                                        ICurrentUserService user,
                                                        bool includeSelf = false)
        => query.AuthorizeScope(user, AppPermissions.AttendanceManage, includeSelf);

    public static bool ActorAllowed(bool hasManagePermission, bool isSupervisor)
        => hasManagePermission || isSupervisor;

    public static IQueryable<Guid> OverlappingIds(AppDbContext db)
        => from original in db.AttendanceSessions.IgnoreQueryFilters(["SoftDelete"])
           join active in db.AttendanceSessions.Where(s => s.DeletedAt == null)
               on original.EmployeeId equals active.EmployeeId
           where original.Id != active.Id &&
                 (original.CheckOut == null || active.CheckIn < original.CheckOut) &&
                 (active.CheckOut == null || active.CheckOut > original.CheckIn)
           select original.Id;

    public static async Task PopulateAsync(AppDbContext db,
                                           ICurrentUserService user,
                                           ClaimsPrincipal principal,
                                           IEnumerable<SessionResponse> responses,
                                           CancellationToken ct)
    {
        var rows = responses.ToList();

        if (rows.Count == 0)
            return;

        var ids = rows.Select(r => r.Id).ToArray();
        var edit = await db.AttendanceSessions.Managed(user, true).Where(s => ids.Contains(s.Id))
                           .Select(s => s.Id).ToHashSetAsync(ct);
        var delete = await db.AttendanceSessions.Managed(user).Where(s => ids.Contains(s.Id))
                             .Select(s => s.Id).ToHashSetAsync(ct);
        var restore = await db.AttendanceSessions.Managed(user).IgnoreQueryFilters(["SoftDelete"])
                              .Where(s => ids.Contains(s.Id) && s.DeletedAt != null).Select(s => s.Id)
                              .ToHashSetAsync(ct);
        var reports = await db.AttendanceSessions.IgnoreQueryFilters(["SoftDelete"])
                              .Where(s => ids.Contains(s.Id) &&
                                          s.Employee.Supervisors.Any(link
                                              => link.DeletedAt == null && link.SupervisorId == user.EmployeeId))
                              .Select(s => s.Id).ToHashSetAsync(ct);
        var overlaps = rows.Any(r => r.DeletedAt.HasValue)
                           ? await OverlappingIds(db).Where(id => ids.Contains(id)).ToHashSetAsync(ct)
                           : [];
        var manage = principal.HasClaim("permissions", AppPermissions.AttendanceManage);

        foreach (var row in rows)
        {
            var actor = ActorAllowed(manage, reports.Contains(row.Id));
            row.EditDenialReason = RecordActionRules.Active(row.DeletedAt, actor, edit.Contains(row.Id));
            row.DeleteDenialReason = RecordActionRules.Active(row.DeletedAt, actor, delete.Contains(row.Id));
            row.RestoreDenialReason = RecordActionRules.Restore(
                row.DeletedAt,
                actor,
                restore.Contains(row.Id),
                overlaps.Contains(row.Id) ? RecordActionDenialCode.SessionOverlap : null);
            row.CanEdit = row.EditDenialReason == null;
            row.CanDelete = row.DeleteDenialReason == null;
            row.CanRestore = row.RestoreDenialReason == null;
        }
    }
}