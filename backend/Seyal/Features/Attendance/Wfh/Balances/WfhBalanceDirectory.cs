using System.Security.Cryptography;
using System.Text;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Wfh;

internal sealed class WfhDirectoryEmployee
{
    public Guid EmployeeId { get; set; }
    public Guid OrganizationId { get; set; }
    public string? EmployeeCode { get; set; }
    public string EmployeeName { get; set; } = "";
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public string Timezone { get; set; } = "UTC";
    public bool IsDirectReport { get; set; }
}

internal static class WfhBalanceDirectory
{
    // Resolve assignments and local dates from the request clock, including scheduled hires.
    // Keeping this queryable lets list counts, filters, paging and lookup choices run in PostgreSQL.
    private static IQueryable<WfhDirectoryEmployee> Employees(AppDbContext db, ICurrentUserService user)
    {
        var now = new DateTimeOffset(user.UtcNow);

        return from employee in db.Employees.AsNoTracking()
               let organizationToday =
                   DateOnly.FromDateTime(ZonedDateSql.LocalTime(employee.Organization.Timezone, now))
               let assignment = employee.Assignments.FirstOrDefault(a => a.CancelledAt == null &&
                                                                         ((a.EffectiveFrom <= organizationToday &&
                                                                           (a.EffectiveTo == null ||
                                                                            organizationToday < a.EffectiveTo)) ||
                                                                          (organizationToday < employee.JoinedAt &&
                                                                           a.EffectiveFrom == employee.JoinedAt)))
               select new WfhDirectoryEmployee
               {
                   EmployeeId = employee.Id, OrganizationId = employee.OrganizationId,
                   EmployeeCode = employee.EmployeeCode,
                   EmployeeName = employee.User.FirstName + " " + employee.User.LastName,
                   BranchId = assignment == null ? null : assignment.BranchId,
                   BranchName = assignment == null ? null : assignment.Branch.Name,
                   DepartmentId = assignment == null ? null : assignment.DepartmentId,
                   DepartmentName = assignment == null || assignment.Department == null
                                        ? null
                                        : assignment.Department.Name,
                   Timezone = assignment == null
                                  ? employee.Organization.Timezone
                                  : assignment.Branch.Timezone ?? employee.Organization.Timezone,
                   IsDirectReport = employee.Supervisors.Any(s => s.SupervisorId == user.EmployeeId)
               };
    }

    public static IQueryable<WfhDirectoryEmployee> VisibleEmployees(AppDbContext db, ICurrentUserService user)
    {
        var query = Employees(db, user);

        if (!user.EmployeeId.HasValue)
            return query.Where(e => false);

        return query.ApplyBranchScope(
            user,
            AppPermissions.AttendanceRead,
            e => e.BranchId,
            department: e => e.DepartmentId,
            directReport: e => e.IsDirectReport);
    }

    public static IQueryable<WfhDirectoryEmployee> ManagedEmployees(AppDbContext db, ICurrentUserService user)
        => Employees(db, user).ApplyBranchScope(
            user,
            AppPermissions.AttendanceManage,
            e => e.BranchId,
            department: e => e.DepartmentId,
            directReport: user.GetScope(AppPermissions.AttendanceManage).AllowsDirectReportsOnly
                              ? e => e.IsDirectReport
                              : null);

    public static IQueryable<WfhBalanceDirectoryResponse> Query(AppDbContext db,
                                                                ICurrentUserService user,
                                                                bool management = false)
    {
        var now = new DateTimeOffset(user.UtcNow);
        var employees = management ? ManagedEmployees(db, user) : VisibleEmployees(db, user);
        var managedIds = ManagedEmployees(db, user).Select(e => e.EmployeeId);

        return from employee in employees
               let policy = db.WfhPolicies.Where(p => p.BranchId == employee.BranchId || p.BranchId == null)
                              .OrderByDescending(p => p.BranchId != null).FirstOrDefault()
               let enabled = policy != null && policy.IsEnabled

               // PostgreSQL date plus a month interval yields a timestamp, so use timestamp
               // arithmetic throughout and cast the completed boundaries to dates.
               let localTime = ZonedDateSql.LocalTime(employee.Timezone, now)
               let monthStart = localTime.AddDays(1 - localTime.Day)
               let yearly = policy != null && policy.Period == WfhAllocationPeriod.Yearly
               let periodStart = yearly
                                     ? monthStart.AddMonths(
                                         policy.ResetMonth -
                                         localTime.Month -
                                         (localTime.Month < policy.ResetMonth ? 12 : 0))
                                     : monthStart
               let start = DateOnly.FromDateTime(periodStart)
               let end = DateOnly.FromDateTime(periodStart.AddMonths(yearly ? 12 : 1).AddDays(-1))
               let balance = db.WfhBalances.FirstOrDefault(b => b.EmployeeId == employee.EmployeeId &&
                                                                b.PeriodStart == start &&
                                                                b.PeriodEnd == end)
               select new WfhBalanceDirectoryResponse
               {
                   OrganizationId = employee.OrganizationId, EmployeeId = employee.EmployeeId,
                   EmployeeCode = employee.EmployeeCode, EmployeeName = employee.EmployeeName,
                   BranchId = employee.BranchId, BranchName = employee.BranchName,
                   DepartmentId = employee.DepartmentId, DepartmentName = employee.DepartmentName,
                   Eligibility = policy == null ? WfhEligibility.NoPolicy :
                                 policy.IsEnabled ? WfhEligibility.Eligible : WfhEligibility.PolicyDisabled,
                   PolicyId = enabled ? policy!.Id : null,
                   PolicyVersion = enabled ? policy!.xmin.ToString() : null,
                   Period = enabled ? policy!.Period : null,
                   PeriodStart = enabled ? start : null, PeriodEnd = enabled ? end : null,
                   BalanceId = enabled && balance != null ? balance.Id : null,
                   BalanceVersion = enabled && balance != null ? balance.xmin.ToString() : null,
                   AllottedDays = enabled ? policy!.AllottedDays : null,
                   AdjustmentDays = enabled ? balance != null ? balance.AdjustmentDays : 0 : null,
                   UsedDays = enabled ? balance != null ? balance.UsedDays : 0 : null,
                   PendingDays = enabled ? balance != null ? balance.PendingDays : 0 : null,
                   AvailableDays = enabled
                                       ? policy!.AllottedDays +
                                         (balance != null
                                              ? balance.AdjustmentDays - balance.UsedDays - balance.PendingDays
                                              : 0)
                                       : null,
                   CanAdjust = enabled && managedIds.Contains(employee.EmployeeId)
               };
    }

    public static void Complete(WfhBalanceDirectoryResponse row)
    {
        row.AdjustDenialReason = row.Eligibility switch
        {
            WfhEligibility.NoPolicy => "Configure a WFH policy before adjusting this employee's balance.",
            WfhEligibility.PolicyDisabled =>
                "Enable the applicable WFH policy before adjusting this employee's balance.",
            _ when !row.CanAdjust => "Attendance management permission is required for this employee's organization.",
            _ => null
        };
        row.AdjustmentToken = row.CanAdjust ? Token(row) : null;
    }

    private static string Token(WfhBalanceDirectoryResponse row)
    {
        var fingerprint = FormattableString.Invariant(
            $"wfh-adjust-v1|{row.OrganizationId:D}|{row.EmployeeId:D}|{row.BranchId:D}|{row.PolicyId:D}|{row.PolicyVersion}|{row.PeriodStart:yyyy-MM-dd}|{row.PeriodEnd:yyyy-MM-dd}|{row.BalanceId:D}|{row.BalanceVersion}");
        if (row.BalanceId == null)
            fingerprint += "|not-yet-created";

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(fingerprint)));
    }

    public static IGridifyMapper<WfhBalanceDirectoryResponse> Mapper()
    {
        var mapper = new GridifyMapper<WfhBalanceDirectoryResponse>().GenerateMappings();

        foreach (var property in typeof(WfhBalanceDirectoryResponse).GetProperties())
        {
            if (property.GetCustomAttribute<ApiFieldAttribute>() is { Ignore: true })
                mapper.RemoveMap(property.Name);
        }

        return mapper;
    }
}