using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Timesheets;

public static class TimesheetAccess
{
    // Supervisors may override direct reports; self access alone never grants an override.
    public static IQueryable<TimeSheet> Editable(this IQueryable<TimeSheet> query, ICurrentUserService user)
        => query.AuthorizeScope(user, AppPermissions.AttendanceManage, includeDirectReports: true);

    public static async Task PopulateCapabilitiesAsync(AppDbContext db,
                                                       ICurrentUserService user,
                                                       IEnumerable<TimeSheetResponse> responses,
                                                       CancellationToken ct)
    {
        var rows = responses.ToList();
        var ids = rows.Select(r => r.Id).ToArray();
        var editable = await db.TimeSheets.Editable(user).Where(t => ids.Contains(t.Id))
                               .Select(t => t.Id).ToHashSetAsync(ct);

        foreach (var row in rows)
        {
            row.CanEdit = editable.Contains(row.Id);
            row.EditDenialReason =
                row.CanEdit ? null :
                row.DeletedAt.HasValue ? TimesheetDenialCode.RecordDeleted : TimesheetDenialCode.TimesheetEditForbidden;
        }
    }
}