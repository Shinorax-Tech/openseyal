using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Employees;

// PUT replaces the complete onboarding assignment; null clears an optional field.
public class UpdateInitialEmployeeAssignmentRequest
{
    public Guid Id { get; set; }
    public DateOnly JoinedAt { get; set; }
    public Guid BranchId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? DesignationId { get; set; }
    public Guid? ShiftId { get; set; }
    public Guid? WorkWeekProfileId { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class UpdateInitialEmployeeAssignmentEndpoint(AppDbContext db,
                                                     ICurrentUserService user,
                                                     IEmployeeAssignmentService assignments,
                                                     IEmployeeCodeGeneratorService codes,
                                                     ILeavePolicySyncService leavePolicies,
                                                     IStorageService storage)
    : Endpoint<UpdateInitialEmployeeAssignmentRequest, EmployeeResponse>
{
    public override void Configure()
    {
        Put("employees/{id}/initial-assignment");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.EmployeesManage);
        ClaimsAll("organization_id", "seyal_user_id");
    }

    public override async Task HandleAsync(UpdateInitialEmployeeAssignmentRequest req, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await assignments.LockAsync(user.OrganizationId!.Value, req.Id, ct);
        var employee = await db.Employees.AuthorizeScope(user, AppPermissions.EmployeesManage)
                               .Include(e => e.Assignments)
                               .SingleOrDefaultAsync(e => e.Id == req.Id, ct);

        if (employee == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }
        db.RequireVersion(employee, req.IfMatch);

        if (!user.CanAccessBranch(req.BranchId, AppPermissions.EmployeesManage))
            throw new ApiException(403, "You cannot assign employees to this branch.");
        if (req.JoinedAt == default || (employee.ExitDate.HasValue && req.JoinedAt > employee.ExitDate))
            throw new ApiException(400, "A valid joining date within the employment period is required.");

        var initial = employee.Assignments.SingleOrDefault(a => a.CancelledAt == null &&
                                                                a.EffectiveFrom == employee.JoinedAt);

        if (initial != null && !user.CanAccessBranch(initial.BranchId, AppPermissions.EmployeesManage))
            throw new ApiException(403, "Source branch is outside your scope.");

        var today = await assignments.TodayAsync(employee.OrganizationId, ct);
        var canReplace = employee.JoinedAt >= today &&
                         !await EmployeeHistoryRegistry.HasRecordsAsync(db, employee.Id, ct);

        if (!canReplace)
        {
            throw new ApiException(
                409,
                "Initial assignment corrections require a date on/before joining and no registered business history. Use a later transfer.");
        }

        var target = new EmployeeTransferRequest
        {
            BranchId = req.BranchId, DepartmentId = req.DepartmentId,
            DesignationId = req.DesignationId, ShiftId = req.ShiftId,
            WorkWeekProfileId = req.WorkWeekProfileId
        };
        await TransferRules.ValidateTargetAsync(db, target, ct);

        if (req.JoinedAt != employee.JoinedAt &&
            !await EmployeeJoinDateCorrection.TryApplyAsync(db, employee, req.JoinedAt, ct))
            throw new ApiException(409, "Joining date conflicts with assignments or recorded history.");

        if (initial == null)
        {
            if (employee.Assignments.Any(a => a.CancelledAt == null && a.EffectiveFrom <= req.JoinedAt))
                throw new ApiException(409, "Joining date conflicts with existing assignments.");

            initial = new()
            {
                OrganizationId = employee.OrganizationId, EmployeeId = employee.Id,
                EffectiveFrom = req.JoinedAt,
                EffectiveTo = employee.Assignments.Where(a => a.CancelledAt == null)
                                      .Min(a => (DateOnly?)a.EffectiveFrom)
            };
            db.EmployeeAssignments.Add(initial);
        }
        var oldBranch = initial.BranchId;
        initial.BranchId = req.BranchId;
        initial.DepartmentId = req.DepartmentId;
        initial.DesignationId = req.DesignationId;
        initial.ShiftId = req.ShiftId;
        initial.WorkWeekProfileId = req.WorkWeekProfileId;

        if (req.JoinedAt <= today)
        {
            // A later effective transfer remains authoritative.
            var current = employee.Assignments.Where(a => a.CancelledAt == null && a.EffectiveFrom <= today)
                                  .MaxBy(a => a.EffectiveFrom);
            if ((current == null || current == initial) && oldBranch != Guid.Empty && oldBranch != req.BranchId)
                await leavePolicies.ClampBalancesForBranchTransferAsync(employee, oldBranch, req.BranchId, ct);

            if (employee.EmployeeCode == null)
            {
                employee.EmployeeCode = await codes.GenerateNextCodeAsync(
                                            employee.OrganizationId,
                                            current?.BranchId ?? req.BranchId,
                                            employee.JoinedAt,
                                            ct);
            }
        }
        db.Entry(employee).Property(e => e.UpdatedAt).IsModified = true;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        var response =
            await TransferRules.EmployeeResponseAsync(db, assignments, employee, ct, storage.PublicCdnPrefix, user);
        await Send.OkAsync(response, ct);
    }
}