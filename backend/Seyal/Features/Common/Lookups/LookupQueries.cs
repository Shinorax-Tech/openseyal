using System.Globalization;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Timesheets;
using Seyal.Features.Attendance.Wfh;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Common.Lookups;

internal sealed class LookupScope
{
    public Guid? BranchId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? EmployeeId { get; set; }
}

internal static class LookupQueries
{
    public static IQueryable<LookupOption> Choices(AppDbContext db,
                                                   ICurrentUserService user,
                                                   LookupRequest req,
                                                   string kind)
    {
        if (req.Context is LookupContext.DepartmentTarget or
                           LookupContext.DesignationTarget or
                           LookupContext.ApprovalConfigurationTarget)
            return OrganizationLookupQueries.TargetChoices(db, user, req, kind);

        if (req.Context == LookupContext.RoleAssignmentTarget)
            return RoleAssignmentLookupQueries.Choices(db, user, req, kind);

        var rows = OperationalLookupQueries.FilterRows(db, user, req) ?? FilterRows(db, user, req.Context);

        if (rows == null)
        {
            var permission = TargetPermission(req.Context);
            var scope = user.GetScope(permission);

            if (!scope.HasAny)
                throw new ApiException(403, "No access to the consuming operation.");

            if (req.Context is LookupContext.AttendancePolicyTarget or
                               LookupContext.LeavePolicyTarget or
                               LookupContext.WfhPolicyTarget or
                               LookupContext.PayrollRunTarget or
                               LookupContext.PublicHolidayTarget or
                               LookupContext.ResignationPolicyTarget)
            {
                if (kind != "branches" || req.DepartmentId.HasValue)
                    throw new ApiException(400, "This operation accepts branch choices only.");

                var allowedBranches = scope.AllowedBranchIds.ToArray();

                return db.Branches.Where(b => (scope.IsGlobal || allowedBranches.Contains(b.Id)) &&
                                              (!req.BranchId.HasValue || b.Id == req.BranchId))
                         .Select(b => new LookupOption { Id = b.Id, Name = b.Name });
            }
            var dated = req.Context is LookupContext.SessionTarget or
                                       LookupContext.PayDeductionTarget or
                                       LookupContext.PayrollAdjustmentTarget or
                                       LookupContext.SalaryRevisionTarget;
            var date = dated ? req.Date!.Value : user.ScopeDate;
            var employees = dated
                                ? db.Employees.AuthorizeScopeAtDate(user, permission, date)
                                : db.Employees.AuthorizeScope(user, permission);
            if (req.Context == LookupContext.OnboardingTarget)
                employees = employees.Where(e => e.Status == EmployeeStatus.Active);
            rows = EmployeeRows(employees, date);
            if (req.BranchId.HasValue)
                rows = rows.Where(r => r.BranchId == req.BranchId);
            if (req.DepartmentId.HasValue)
                rows = rows.Where(r => r.DepartmentId == req.DepartmentId);

            // Branch/department targets must also work before any employees have been assigned.
            if (kind != "employees")
            {
                var branches = scope.AllowedBranchIds.ToArray();
                var departments = scope.AllowedDepartmentIds.ToArray();
                var org = db.Departments.Where(d
                    => scope.IsGlobal ||
                       branches.Contains(d.BranchId) ||
                       departments.Contains(d.Id) ||
                       rows.Any(r => r.DepartmentId == d.Id));
                if (req.BranchId.HasValue)
                    org = org.Where(d => d.BranchId == req.BranchId);
                if (req.DepartmentId.HasValue)
                    org = org.Where(d => d.Id == req.DepartmentId);

                if (kind == "departments")
                    return org.Select(d => new LookupOption { Id = d.Id, Name = d.Name });

                return db.Branches.Where(b
                             => (scope.IsGlobal ||
                                 branches.Contains(b.Id) ||
                                 org.Any(d => d.BranchId == b.Id) ||
                                 rows.Any(r => r.BranchId == b.Id)) &&
                                (!req.BranchId.HasValue || b.Id == req.BranchId) &&
                                (!req.DepartmentId.HasValue || org.Any(d => d.BranchId == b.Id)))
                         .Select(b => new LookupOption { Id = b.Id, Name = b.Name });
            }
        }
        if (req.BranchId.HasValue)
            rows = rows.Where(r => r.BranchId == req.BranchId);
        if (req.DepartmentId.HasValue)
            rows = rows.Where(r => r.DepartmentId == req.DepartmentId);

        return kind switch
        {
            "branches" => db.Branches.Where(b => rows.Any(r => r.BranchId == b.Id))
                            .Select(b => new LookupOption { Id = b.Id, Name = b.Name }),
            "departments" => db.Departments.Where(d => rows.Any(r => r.DepartmentId == d.Id))
                               .Select(d => new LookupOption { Id = d.Id, Name = d.Name }),
            _ => db.Employees.Where(e => rows.Any(r => r.EmployeeId == e.Id))
                   .Select(e => new LookupOption
                   {
                       Id = e.Id,
                       Name = e.User.FirstName +
                              " " +
                              e.User.LastName +
                              (e.EmployeeCode == null ? "" : " (" + e.EmployeeCode + ")")
                   })
        };
    }

    private static IQueryable<LookupScope>? FilterRows(AppDbContext db, ICurrentUserService user, LookupContext context)
        => context switch
        {
            LookupContext.TimesheetTarget => Rows(db.TimeSheets.Editable(user)),
            LookupContext.TimesheetFilter => Rows(
                db.TimeSheets.AuthorizeScope(user, AppPermissions.AttendanceRead, true, true)),
            LookupContext.SessionFilter => Rows(
                db.AttendanceSessions.AuthorizeScope(user, AppPermissions.AttendanceRead, true, true)),
            LookupContext.RegularizationFilter => Rows(
                db.AttendanceRegularizationRequests.AuthorizeAnyScope(
                    user,
                    [AppPermissions.AttendanceRead, AppPermissions.AttendanceManage],
                    true,
                    true)),
            LookupContext.LeaveRequestFilter => Rows(
                db.LeaveRequests.AuthorizeAnyScope(
                    user,
                    [AppPermissions.LeavesRead, AppPermissions.LeavesApprove],
                    true,
                    true)),
            LookupContext.WfhRequestFilter => Rows(
                db.WfhRequests.AuthorizeAnyScope(
                    user,
                    [AppPermissions.AttendanceRead, AppPermissions.AttendanceManage],
                    true,
                    true)),
            LookupContext.ResignationFilter => Rows(
                db.ResignationRequests.AuthorizeAnyScope(
                    user,
                    [AppPermissions.ResignationsRead, AppPermissions.ResignationsApprove],
                    true,
                    true)),
            LookupContext.ReimbursementClaimFilter => Rows(
                db.ReimbursementClaims.AuthorizeAnyScope(
                    user,
                    [AppPermissions.ReimbursementsRead, AppPermissions.ReimbursementsApprove],
                    true,
                    true)),
            LookupContext.PayslipFilter => Rows(db.PaySlips.AuthorizeScope(user, AppPermissions.PayrollRead)),
            LookupContext.ProductivityFilter => Rows(
                db.DailyProductivityLogs.AuthorizeScope(user, AppPermissions.AttendanceRead, true, true)),
            LookupContext.SalaryFilter => Rows(db.Salaries.AuthorizeScope(user, AppPermissions.PayrollRead, true)),
            LookupContext.SalaryRevisionFilter => Rows(
                db.SalaryRevisions.AuthorizeAnyScope(
                    user,
                    [AppPermissions.PayrollManage, AppPermissions.PayrollRead, AppPermissions.PayrollApprove])),
            LookupContext.PayDeductionFilter => Rows(
                db.PayDeductions.AuthorizeAnyScope(
                    user,
                    [AppPermissions.PayDeductionsManage, AppPermissions.AttendanceRead, AppPermissions.PayrollRead])),
            LookupContext.PayrollAdjustmentFilter => Rows(
                db.PayrollAdjustments.AuthorizeAnyScope(
                    user,
                    [AppPermissions.PayrollRead, AppPermissions.PayrollManage])),
            LookupContext.TaxDeclarationFilter => Rows(
                db.InvestmentDeclarations.AuthorizeAnyScope(
                    user,
                    [AppPermissions.PayrollRead, AppPermissions.TaxDeclarationsApprove])),
            LookupContext.FbpDeclarationFilter => Rows(
                db.EmployeeFbpDeclarations.AuthorizeAnyScope(
                    user,
                    [AppPermissions.PayrollRead, AppPermissions.PayrollApprove])),
            LookupContext.LeaveBalanceFilter => BalanceRows(db, user),
            LookupContext.LeaveTransactionFilter => Rows(
                db.LeaveTransactions.AuthorizeScope(user, AppPermissions.LeavesRead, true, true)),
            LookupContext.WfhBalanceFilter => WfhBalanceDirectory.VisibleEmployees(db, user).Select(e => new LookupScope
            {
                EmployeeId = e.EmployeeId, BranchId = e.BranchId, DepartmentId = e.DepartmentId
            }),
            LookupContext.EmployeeFilter => EmployeeRows(
                db.Employees.AuthorizeScope(user, AppPermissions.EmployeesRead),
                user.ScopeDate),
            _ => OrganizationLookupQueries.FilterRows(db, user, context)
        };

    private static IQueryable<LookupScope> BalanceRows(AppDbContext db, ICurrentUserService user)
    {
        var ids = db.LeaveBalances.AuthorizeScope(user, AppPermissions.LeavesRead, true, true)
                    .Select(b => b.EmployeeId);

        return EmployeeRows(db.Employees.Where(e => ids.Contains(e.Id)), user.ScopeDate);
    }

    private static string TargetPermission(LookupContext context)
        => context switch
        {
            LookupContext.EmployeeTarget or LookupContext.OnboardingTarget => AppPermissions.EmployeesManage,
            LookupContext.SessionTarget or LookupContext.AttendancePolicyTarget or LookupContext.WfhPolicyTarget =>
                AppPermissions.AttendanceManage,
            LookupContext.LeaveBalanceTarget or LookupContext.LeavePolicyTarget => AppPermissions.LeavesManage,
            LookupContext.PayDeductionTarget => AppPermissions.PayDeductionsManage,
            LookupContext.PayrollAdjustmentTarget or LookupContext.SalaryRevisionTarget => AppPermissions.PayrollManage,
            LookupContext.PayrollRunTarget => AppPermissions.PayrollRun,
            LookupContext.PublicHolidayTarget => AppPermissions.PublicHolidaysManage,
            LookupContext.ResignationPolicyTarget => AppPermissions.ResignationsManage,
            _ => throw new ApiException(400, "Unsupported lookup context.")
        };

    private static IQueryable<LookupScope> Rows<T>(IQueryable<T> query) where T : class, IHistoricalOrgStamped
        => query.Select(r => new LookupScope
        {
            BranchId = EF.Property<Guid>(r, "BranchId"),
            DepartmentId = EF.Property<Guid?>(r, "DepartmentId"),
            EmployeeId = EF.Property<Guid>(r, "EmployeeId")
        });

    private static IQueryable<LookupScope> EmployeeRows(IQueryable<Employee> query, DateOnly date)
        => query.Select(e => new LookupScope
        {
            EmployeeId = e.Id,
            BranchId = e.Assignments.Where(a => a.CancelledAt == null &&
                                                ((a.EffectiveFrom <= date &&
                                                  (a.EffectiveTo == null || date < a.EffectiveTo)) ||
                                                 (date < e.JoinedAt && a.EffectiveFrom == e.JoinedAt)))
                        .Select(a => (Guid?)a.BranchId).FirstOrDefault(),
            DepartmentId = e.Assignments.Where(a => a.CancelledAt == null &&
                                                    ((a.EffectiveFrom <= date &&
                                                      (a.EffectiveTo == null || date < a.EffectiveTo)) ||
                                                     (date < e.JoinedAt && a.EffectiveFrom == e.JoinedAt)))
                            .Select(a => a.DepartmentId).FirstOrDefault()
        });

    public static Task<Paging<LookupOption>> PageAsync(IQueryable<LookupOption> query,
                                                       LookupRequest req,
                                                       CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(req.Search))
        {
            var search = req.Search.Trim().ToLower(CultureInfo.InvariantCulture);
            query = query.Where(o => o.Name.ToLower().Contains(search));
        }

        return query.AsNoTracking().OrderBy(o => o.Name).ThenBy(o => o.Id)
                    .GridifyAsync(new GridifyQuery { Page = req.Page, PageSize = req.PageSize }, ct);
    }
}