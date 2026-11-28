using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Attendance.Team;
using Seyal.Features.Files.Attachments;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Common.Lookups;

internal static class OperationalLookupQueries
{
    public static IQueryable<LookupScope>? FilterRows(AppDbContext db, ICurrentUserService user, LookupRequest req)
    {
        var context = req.Context;

        if (context == LookupContext.FileFilter)
        {
            return db.Files.ScopeFiles(db, user).Select(f => new LookupScope
            {
                BranchId = f.BranchId,
                DepartmentId = f.Employee != null ? f.Employee.DepartmentId : null,
                EmployeeId = f.EmployeeId
            });
        }

        if (context == LookupContext.AuditLogFilter)
        {
            if (!user.HasPermission(AppPermissions.AuditLogsRead))
                throw new ApiException(403, "No access to audit records.");

            return db.AuditLogs.AuthorizeScope(user, AppPermissions.AuditLogsRead).Select(a => new LookupScope
            {
                BranchId = a.BranchId, DepartmentId = null, EmployeeId = a.EmployeeId
            });
        }

        if (context == LookupContext.TeamMonitorFilter)
        {
            return TeamPresenceQueries.VisibleAssignments(db, user, req.Date ?? user.ScopeDate)
                                      .Select(a => new LookupScope
                                      {
                                          BranchId = a.BranchId, DepartmentId = a.DepartmentId,
                                          EmployeeId = a.EmployeeId
                                      });
        }

        string[] permissions = context switch
        {
            LookupContext.AttendancePolicyFilter or LookupContext.WorkWeekProfileFilter =>
                [AppPermissions.AttendanceManage, AppPermissions.AttendanceRead],
            LookupContext.ShiftFilter =>
                [AppPermissions.AttendanceManage, AppPermissions.AttendanceRead, AppPermissions.EmployeesManage],
            LookupContext.PublicHolidayFilter => [AppPermissions.PublicHolidaysManage, AppPermissions.AttendanceRead],
            LookupContext.LeavePolicyFilter => [AppPermissions.LeavesRead],
            LookupContext.WfhPolicyFilter => [AppPermissions.AttendanceRead],
            LookupContext.ResignationPolicyFilter => [AppPermissions.ResignationsManage],
            LookupContext.InvitationFilter => [AppPermissions.EmployeesRead, AppPermissions.EmployeesManage],
            LookupContext.CandidateFilter => [AppPermissions.EmployeesManage],
            _ => []
        };

        if (permissions.Length == 0)
            return null;

        if (!permissions.Any(user.HasPermission))
            throw new ApiException(403, "No access to the consuming operation.");

        return context switch
        {
            LookupContext.AttendancePolicyFilter => BranchRows(
                db.AttendancePolicies.AuthorizeAnyScope(user, permissions, includeOrganizationDefaults: true)),
            LookupContext.ShiftFilter => BranchRows(
                db.Shifts.AuthorizeAnyScope(user, permissions, includeOrganizationDefaults: true)),
            LookupContext.WorkWeekProfileFilter => BranchRows(
                db.WorkWeekProfiles.AuthorizeAnyScope(user, permissions, includeOrganizationDefaults: true)),
            LookupContext.PublicHolidayFilter => BranchRows(
                db.PublicHolidays.AuthorizeAnyScope(user, permissions, includeOrganizationDefaults: true)),
            LookupContext.LeavePolicyFilter => BranchRows(
                db.LeavePolicies.AuthorizeScope(user, AppPermissions.LeavesRead, includeOrganizationDefaults: true)),
            LookupContext.WfhPolicyFilter => BranchRows(
                db.WfhPolicies.AuthorizeScope(user, AppPermissions.AttendanceRead, includeOrganizationDefaults: true)),
            LookupContext.ResignationPolicyFilter => BranchRows(
                db.ResignationPolicies.AuthorizeScope(
                    user,
                    AppPermissions.ResignationsManage,
                    includeOrganizationDefaults: true)),
            LookupContext.InvitationFilter => db.Invitations.AuthorizeAnyScope(user, permissions).Select(i
                => new LookupScope
                    { BranchId = i.BranchId, DepartmentId = i.DepartmentId, EmployeeId = null }),
            LookupContext.CandidateFilter => db.CandidateOnboardings
                                               .AuthorizeScope(user, AppPermissions.EmployeesManage).Select(c
                                                   => new LookupScope
                                                   {
                                                       BranchId = c.BranchId, DepartmentId = c.DepartmentId,
                                                       EmployeeId = null
                                                   }),
            _ => null
        };
    }

    private static IQueryable<LookupScope> BranchRows<T>(IQueryable<T> query) where T : class
        => query.Select(r => new LookupScope
            { BranchId = EF.Property<Guid?>(r, "BranchId"), DepartmentId = null, EmployeeId = null });
}