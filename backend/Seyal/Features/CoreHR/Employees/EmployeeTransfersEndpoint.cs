using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Employees;

public class EmployeeTransferRequest
{
    public Guid Id { get; set; }
    public Guid BranchId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? DesignationId { get; set; }
    public Guid? ShiftId { get; set; }
    public Guid? WorkWeekProfileId { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class CancelEmployeeTransferRequest
{
    public Guid Id { get; set; }
    public Guid TransferId { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class EmployeeAssignmentResponse
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public bool IsInitial { get; set; }
    public bool CanCancel { get; set; }
    public string EmployeeConcurrencyToken { get; set; } = string.Empty;
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public DateTime? CancelledAt { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public Guid? DesignationId { get; set; }
    public string? DesignationTitle { get; set; }
    public Guid? ShiftId { get; set; }
    public string? ShiftName { get; set; }
    public Guid? WorkWeekProfileId { get; set; }
    public string? WorkWeekProfileName { get; set; }
    public string ConcurrencyToken { get; set; } = string.Empty;
}

public class GetEmployeeAssignmentsRequest : GridifyQuery
{
    public Guid Id { get; set; }
}

public class GetEmployeeAssignmentsEndpoint(AppDbContext db,
                                            ICurrentUserService user,
                                            IEmployeeAssignmentService assignments)
    : Endpoint<GetEmployeeAssignmentsRequest, Paging<EmployeeAssignmentResponse>>
{
    public override void Configure()
    {
        Get("employees/{id}/assignments");
        Group<CoreHRGroup>();
        ClaimsAll("organization_id", "seyal_user_id");
    }

    public override async Task HandleAsync(GetEmployeeAssignmentsRequest req, CancellationToken ct)
    {
        var today = await assignments.TodayAsync(user.OrganizationId!.Value, ct);
        var query = db.EmployeeAssignments.IgnoreQueryFilters(["SoftDelete"]).AsNoTracking()
                      .Where(a => a.EmployeeId == req.Id)
                      .AuthorizeScope(user, AppPermissions.EmployeesRead, true);
        var response = await query.Select(a => new EmployeeAssignmentResponse
        {
            IsInitial = a.EffectiveFrom == a.Employee.JoinedAt,
            CanCancel = a.CancelledAt == null &&
                        a.EffectiveFrom > today &&
                        a.Employee.Assignments.Any(previous => previous.CancelledAt == null &&
                                                               previous.EffectiveFrom < a.EffectiveFrom),
            EmployeeConcurrencyToken = a.Employee.xmin.ToString(),
            Id = a.Id, EmployeeId = a.EmployeeId, BranchId = a.BranchId, BranchName = a.Branch.Name,
            EffectiveFrom = a.EffectiveFrom, EffectiveTo = a.EffectiveTo, CancelledAt = a.CancelledAt,
            DepartmentId = a.DepartmentId, DepartmentName = a.Department != null ? a.Department.Name : null,
            DesignationId = a.DesignationId, DesignationTitle = a.Designation != null ? a.Designation.Title : null,
            ShiftId = a.ShiftId, ShiftName = a.Shift != null ? a.Shift.Name : null,
            WorkWeekProfileId = a.WorkWeekProfileId,
            WorkWeekProfileName = a.WorkWeekProfile != null ? a.WorkWeekProfile.Name : null,
            ConcurrencyToken = a.xmin.ToString()
        }).GridifyAsync(req, ct);
        await Send.OkAsync(response, ct);
    }
}

public class CreateEmployeeTransferEndpoint(AppDbContext db,
                                            ICurrentUserService user,
                                            IEmployeeAssignmentService assignments,
                                            ILeavePolicySyncService leavePolicies,
                                            TimeProvider clock,
                                            IEmployeeCodeGeneratorService employeeCodeGeneratorService,
                                            IStorageService storageService)
    : Endpoint<EmployeeTransferRequest, EmployeeResponse>
{
    public override void Configure()
    {
        Post("employees/{id}/transfers");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.EmployeesManage);
        ClaimsAll("organization_id", "seyal_user_id");
    }

    public override async Task HandleAsync(EmployeeTransferRequest req, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await assignments.LockAsync(user.OrganizationId!.Value, req.Id, ct);
        var employee = await db.Employees.AuthorizeScope(user, AppPermissions.EmployeesManage)
                               .Include(e => e.Assignments).Include(e => e.User)
                               .FirstOrDefaultAsync(e => e.Id == req.Id, ct);

        if (employee == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        if (!user.CanAccessBranch(req.BranchId, AppPermissions.EmployeesManage))
            throw new ApiException(403, "You cannot assign employees to this branch.");

        db.RequireVersion(employee, req.IfMatch);

        if (req.EffectiveFrom < employee.JoinedAt ||
            (employee.ExitDate.HasValue && req.EffectiveFrom > employee.ExitDate))
            throw new ApiException(400, "Transfer date must be within the employment period.");

        var active = employee.Assignments.Where(a => a.CancelledAt == null).OrderBy(a => a.EffectiveFrom).ToArray();
        var sameDate = active.FirstOrDefault(a => a.EffectiveFrom == req.EffectiveFrom);

        if (sameDate != null)
        {
            throw new ApiException(
                409,
                req.EffectiveFrom == employee.JoinedAt
                    ? "Use PUT employees/{id}/initial-assignment to edit onboarding."
                    : "An assignment already starts on this date.");
        }
        var previous = active.LastOrDefault(a => a.EffectiveFrom < req.EffectiveFrom);
        var next = active.FirstOrDefault(a => a.EffectiveFrom > req.EffectiveFrom);

        if (previous != null && !user.CanAccessBranch(previous.BranchId, AppPermissions.EmployeesManage))
            throw new ApiException(403, "You cannot transfer from the source branch.");

        await TransferRules.ValidateTargetAsync(db, req, ct);
        await TransferRules.EnsureNoContradictoryRecordsAsync(
            db,
            req.Id,
            req.EffectiveFrom,
            next?.EffectiveFrom,
            req.BranchId,
            ct);
        previous?.EffectiveTo = req.EffectiveFrom;
        var transfer = new EmployeeAssignment
        {
            OrganizationId = employee.OrganizationId, EmployeeId = employee.Id, BranchId = req.BranchId,
            EffectiveFrom = req.EffectiveFrom, EffectiveTo = next?.EffectiveFrom,
            DepartmentId = req.DepartmentId, DesignationId = req.DesignationId,
            ShiftId = req.ShiftId, WorkWeekProfileId = req.WorkWeekProfileId
        };
        db.EmployeeAssignments.Add(transfer);

        if (req.EffectiveFrom <= await assignments.TodayAsync(employee.OrganizationId, ct))
        {
            // Clamp to the assignment effective today, including any later recorded transfer.
            var today = await assignments.TodayAsync(employee.OrganizationId, ct);
            var target = next != null && next.EffectiveFrom <= today
                             ? active.Last(a => a.EffectiveFrom <= today).BranchId
                             : req.BranchId;
            if (previous != null)
                await leavePolicies.ClampBalancesForBranchTransferAsync(employee, previous.BranchId, target, ct);
            transfer.LeaveBalancesSyncedAt = clock.GetUtcNow().UtcDateTime;
        }

        if (employee.EmployeeCode == null &&
            req.EffectiveFrom <= await assignments.TodayAsync(employee.OrganizationId, ct))
        {
            employee.EmployeeCode = await employeeCodeGeneratorService.GenerateNextCodeAsync(
                                        employee.OrganizationId,
                                        req.BranchId,
                                        employee.JoinedAt,
                                        ct);
        }
        db.Entry(employee).Property(e => e.UpdatedAt).IsModified = true;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        var response = await TransferRules.EmployeeResponseAsync(
                           db,
                           assignments,
                           employee,
                           ct,
                           storageService.PublicCdnPrefix,
                           user);
        await Send.ResponseAsync(response, 201, ct);
    }
}

public class CancelEmployeeTransferEndpoint(AppDbContext db,
                                            ICurrentUserService user,
                                            IEmployeeAssignmentService assignments,
                                            TimeProvider clock,
                                            IStorageService storageService)
    : Endpoint<CancelEmployeeTransferRequest, EmployeeResponse>
{
    public override void Configure()
    {
        Delete("employees/{id}/transfers/{transferId}");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.EmployeesManage);
        ClaimsAll("organization_id", "seyal_user_id");
    }

    public override async Task HandleAsync(CancelEmployeeTransferRequest req, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await assignments.LockAsync(user.OrganizationId!.Value, req.Id, ct);
        var employee = await db.Employees.AuthorizeScope(user, AppPermissions.EmployeesManage)
                               .Include(e => e.Assignments).Include(e => e.User)
                               .FirstOrDefaultAsync(e => e.Id == req.Id, ct);

        if (employee == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }
        var transfer = employee.Assignments.SingleOrDefault(a => a.Id == req.TransferId && a.CancelledAt == null);

        if (transfer == null || !user.CanAccessBranch(transfer.BranchId, AppPermissions.EmployeesManage))
        {
            await Send.NotFoundAsync(ct);

            return;
        }
        db.RequireVersion(employee, req.IfMatch);

        if (transfer.EffectiveFrom <= await assignments.TodayAsync(employee.OrganizationId, ct))
            throw new ApiException(409, "Only future transfers can be cancelled.");

        var previous = employee.Assignments
                               .Where(a => a.CancelledAt == null && a.EffectiveFrom < transfer.EffectiveFrom)
                               .MaxBy(a => a.EffectiveFrom);

        if (previous == null)
        {
            throw new ApiException(
                409,
                "The initial assignment cannot be cancelled. Use PUT employees/{id}/initial-assignment to edit onboarding.");
        }

        if (!user.CanAccessBranch(previous.BranchId, AppPermissions.EmployeesManage))
            throw new ApiException(403, "Source branch is outside your scope.");

        await TransferRules.EnsureNoContradictoryRecordsAsync(
            db,
            req.Id,
            transfer.EffectiveFrom,
            transfer.EffectiveTo,
            previous.BranchId,
            ct);
        previous.EffectiveTo = transfer.EffectiveTo;
        transfer.CancelledAt = clock.GetUtcNow().UtcDateTime;
        db.Entry(employee).Property(e => e.UpdatedAt).IsModified = true;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        var response = await TransferRules.EmployeeResponseAsync(
                           db,
                           assignments,
                           employee,
                           ct,
                           storageService.PublicCdnPrefix,
                           user);
        await Send.OkAsync(response, ct);
    }
}

internal static class TransferRules
{
    public static async Task ValidateTargetAsync(AppDbContext db, EmployeeTransferRequest req, CancellationToken ct)
    {
        if (!await db.Branches.AnyAsync(b => b.Id == req.BranchId, ct))
            throw new ApiException(400, "Invalid branch.");
        if (req.DepartmentId.HasValue &&
            !await db.Departments.AnyAsync(d => d.Id == req.DepartmentId && d.BranchId == req.BranchId, ct))
            throw new ApiException(400, "Department must belong to the target branch.");
        if (req.DesignationId.HasValue &&
            !await db.Designations.AnyAsync(d => d.Id == req.DesignationId && d.DepartmentId == req.DepartmentId, ct))
            throw new ApiException(400, "Designation must belong to the selected department.");
        if (req.ShiftId.HasValue &&
            !await db.Shifts.AnyAsync(
                 s => s.Id == req.ShiftId && (s.BranchId == null || s.BranchId == req.BranchId),
                 ct))
            throw new ApiException(400, "Shift is unavailable in the target branch.");
        if (req.WorkWeekProfileId.HasValue &&
            !await db.WorkWeekProfiles.AnyAsync(
                 s => s.Id == req.WorkWeekProfileId && (s.BranchId == null || s.BranchId == req.BranchId),
                 ct))
            throw new ApiException(400, "Work week profile is unavailable in the target branch.");
    }

    public static async Task EnsureNoContradictoryRecordsAsync(AppDbContext db,
                                                               Guid employeeId,
                                                               DateOnly from,
                                                               DateOnly? to,
                                                               Guid branchId,
                                                               CancellationToken ct)
    {
        if (await db.AttendanceRegularizationRequests
                    .IgnoreQueryFilters(["SoftDelete"]).AnyAsync(
                        r => r.EmployeeId == employeeId &&
                             r.BranchId != branchId &&
                             r.Date >= from &&
                             (to == null || r.Date < to),
                        ct) ||
            await db.TimeSheets.IgnoreQueryFilters(["SoftDelete"]).AnyAsync(
                r => r.EmployeeId == employeeId &&
                     r.BranchId != branchId &&
                     r.Date >= from &&
                     (to == null || r.Date < to),
                ct) ||
            await db.AttendanceSessions.IgnoreQueryFilters(["SoftDelete"]).AnyAsync(
                r => r.EmployeeId == employeeId &&
                     r.BranchId != branchId &&
                     r.Date >= from &&
                     (to == null || r.Date < to),
                ct) ||
            await db.DailyProductivityLogs.IgnoreQueryFilters(["SoftDelete"])
                    .AnyAsync(
                        r => r.EmployeeId == employeeId &&
                             r.BranchId != branchId &&
                             r.Date >= from &&
                             (to == null || r.Date < to),
                        ct) ||
            await db.PayDeductions.IgnoreQueryFilters(["SoftDelete"]).AnyAsync(
                r => r.EmployeeId == employeeId &&
                     r.BranchId != branchId &&
                     r.Date >= from &&
                     (to == null || r.Date < to),
                ct) ||
            await db.Salaries.IgnoreQueryFilters(["SoftDelete"]).AnyAsync(
                r => r.EmployeeId == employeeId &&
                     r.BranchId != branchId &&
                     r.EffectiveFrom >= from &&
                     (to == null || r.EffectiveFrom < to),
                ct) ||
            await db.ResignationRequests.IgnoreQueryFilters(["SoftDelete"])
                    .AnyAsync(
                        r => r.EmployeeId == employeeId &&
                             r.BranchId != branchId &&
                             r.NoticeDate >= from &&
                             (to == null || r.NoticeDate < to),
                        ct) ||
            await db.EmployeeSeparations.IgnoreQueryFilters(["SoftDelete"])
                    .AnyAsync(
                        r => r.EmployeeId == employeeId &&
                             r.BranchId != branchId &&
                             r.LastWorkingDay >= from &&
                             (to == null || r.LastWorkingDay < to),
                        ct) ||
            await db.PayrollAdjustments.IgnoreQueryFilters(["SoftDelete"]).AnyAsync(
                r => r.EmployeeId == employeeId &&
                     r.BranchId != branchId &&
                     r.AttributionDate >= from &&
                     (to == null || r.AttributionDate < to),
                ct) ||
            await db.ReimbursementClaims.IgnoreQueryFilters(["SoftDelete"])
                    .AnyAsync(
                        r => r.EmployeeId == employeeId &&
                             r.BranchId != branchId &&
                             r.ClaimDate >= from &&
                             (to == null || r.ClaimDate < to),
                        ct) ||
            await db.RequestDayAllocations.AnyAsync(
                r => r.EmployeeId == employeeId &&
                     r.BranchId != branchId &&
                     r.Date >= from &&
                     (to == null || r.Date < to),
                ct) ||
            await db.PaySlips.IgnoreQueryFilters(["SoftDelete"]).AnyAsync(
                r => r.EmployeeId == employeeId &&
                     r.BranchId != branchId &&
                     r.PayPeriodEnd >= from &&
                     (to == null || r.PayPeriodEnd < to),
                ct) ||
            await db.PayslipBranchAllocations.AnyAsync(
                r => r.EmployeeId == employeeId &&
                     r.BranchId != branchId &&
                     r.SegmentEnd >= from &&
                     (to == null || r.SegmentStart < to),
                ct))
        {
            throw new ApiException(
                409,
                "Transfer date conflicts with recorded transaction ownership. Choose a date that preserves historical records.");
        }
    }

    public static async Task<EmployeeResponse> EmployeeResponseAsync(AppDbContext db,
                                                                     IEmployeeAssignmentService service,
                                                                     Employee employee,
                                                                     CancellationToken ct,
                                                                     string cdnPrefix,
                                                                     ICurrentUserService user)
    {
        var response = await db.Employees
                               .AsNoTracking().Where(e => e.Id == employee.Id)
                               .Select(EmployeeResponseProjection.Selector(cdnPrefix)).SingleAsync(ct);
        await RoleAssignmentAccess.PopulateAsync(db, user, response.Id, response.RoleAssignments, ct);

        return response;
    }
}