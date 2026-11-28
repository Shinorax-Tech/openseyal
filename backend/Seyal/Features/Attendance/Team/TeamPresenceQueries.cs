using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Team;

public static class TeamPresenceQueries
{
    public static IQueryable<EmployeeAssignment> VisibleAssignments(AppDbContext db,
                                                                    ICurrentUserService user,
                                                                    DateOnly date)
        => db.EmployeeAssignments.AuthorizeScope(user, AppPermissions.AttendanceRead, true, true)
             .Where(a => a.CancelledAt == null &&
                         a.EffectiveFrom <= date &&
                         (a.EffectiveTo == null || date < a.EffectiveTo) &&
                         a.Employee.JoinedAt <= date &&
                         (a.Employee.ExitDate == null || a.Employee.ExitDate >= date));
}