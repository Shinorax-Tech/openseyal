using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Adjustments;

public class UpdatePayrollAdjustmentRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Guid EmployeeId { get; set; }
    public PayslipLineItemType AdjustmentType { get; set; }
    public Guid ComponentId { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateOnly AttributionDate { get; set; }
    public DateOnly PayPeriodStart { get; set; }
    public DateOnly PayPeriodEnd { get; set; }
}

public class UpdatePayrollAdjustmentValidator : Validator<UpdatePayrollAdjustmentRequest>
{
    public UpdatePayrollAdjustmentValidator()
    {
        RuleFor(x => x.AdjustmentType)
            .Must(x => x is PayslipLineItemType.Earning or PayslipLineItemType.Deduction)
            .WithMessage("AdjustmentType must be either Earning or Deduction.");

        RuleFor(x => x.AttributionDate).NotEmpty();
        RuleFor(x => x.Amount).NotEqual(0).WithMessage("Amount cannot be zero.");
        RuleFor(x => x.Reason).MaximumLength(1024).WithMessage("Reason cannot exceed 1024 characters.");
        RuleFor(x => x.PayPeriodStart).LessThanOrEqualTo(x => x.PayPeriodEnd)
                                      .WithMessage("PayPeriodStart must be before or equal to PayPeriodEnd.");
    }
}

public class UpdatePayrollAdjustmentEndpoint(AppDbContext dbContext,
                                             ICurrentUserService currentUser,
                                             IEmployeeAssignmentService assignments)
    : Endpoint<UpdatePayrollAdjustmentRequest, PayrollAdjustmentResponse, UpdatePayrollAdjustmentMapper>
{
    public override void Configure()
    {
        Patch("{id}");
        Group<PayrollAdjustmentGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage);
    }

    public override async Task HandleAsync(UpdatePayrollAdjustmentRequest req, CancellationToken ct)
    {
        var adjustment = await dbContext.PayrollAdjustments.AuthorizeScope(
                                            currentUser,
                                            AppPermissions.PayrollManage)
                                        .Include(a => a.Employee).ThenInclude(e => e.User)
                                        .Include(a => a.Employee).ThenInclude(e => e.Branch)
                                        .Include(a => a.Employee).ThenInclude(e => e.Department)
                                        .Include(a => a.EarningComponent)
                                        .Include(a => a.DeductionComponent)
                                        .FirstOrDefaultAsync(a => a.Id == req.Id, ct);

        if (adjustment == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(adjustment, req.IfMatch);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        await assignments.LockAsync(adjustment.OrganizationId, adjustment.EmployeeId, ct);
        var isLocked = await PayrollAdjustmentPeriods.IsLockedAsync(
                           dbContext,
                           adjustment.EmployeeId,
                           adjustment.PayPeriodStart,
                           adjustment.PayPeriodEnd,
                           ct);

        if (isLocked)
            throw new ApiException(409, "Cannot modify an adjustment linked to a finalized payroll run.");

        var isNewPeriodLocked = await PayrollAdjustmentPeriods.IsLockedAsync(
                                    dbContext,
                                    req.EmployeeId,
                                    req.PayPeriodStart,
                                    req.PayPeriodEnd,
                                    ct);

        if (isNewPeriodLocked)
            throw new ApiException(409, "Cannot move an adjustment to a finalized payroll run period.");

        var organizationId = currentUser.OrganizationId!.Value;

        if (req.EmployeeId != adjustment.EmployeeId || req.AttributionDate != adjustment.AttributionDate)
        {
            var employeeExists =
                await dbContext.Employees.AnyAsync(
                    e => e.Id == req.EmployeeId && e.OrganizationId == organizationId,
                    ct);

            if (!employeeExists)
                throw new ApiException(400, "Invalid employee.", "EmployeeId");
        }

        // Validate component
        if (req.AdjustmentType == PayslipLineItemType.Earning)
        {
            var earningExists = await dbContext.EarningComponents
                                               .AnyAsync(
                                                   c => c.Id == req.ComponentId &&
                                                        c.OrganizationId == organizationId &&
                                                        c.Status == ComponentStatus.Active,
                                                   ct);

            if (!earningExists)
                throw new ApiException(400, "Invalid or inactive earning component.", "ComponentId");
        }
        else
        {
            var deductionExists = await dbContext.DeductionComponents
                                                 .AnyAsync(
                                                     c => c.Id == req.ComponentId &&
                                                          c.OrganizationId == organizationId &&
                                                          c.Status == ComponentStatus.Active,
                                                     ct);

            if (!deductionExists)
                throw new ApiException(400, "Invalid or inactive deduction component.", "ComponentId");
        }

        Map.UpdateEntity(req, adjustment);

        await dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        adjustment.Employee = await dbContext.Employees
                                             .Include(e => e.Branch).Include(e => e.Department).Include(e => e.User)
                                             .FirstAsync(
                                                 e => e.Id == adjustment.EmployeeId,
                                                 ct);
        var response = Map.FromEntity(adjustment);
        response.Currency = await dbContext.Branches.Where(b => b.Id == adjustment.BranchId)
                                           .Select(b => b.Currency).FirstOrDefaultAsync(ct) ??
                            CurrencyCode.XXX;
        await Send.OkAsync(response, ct);
    }
}

public sealed class
    UpdatePayrollAdjustmentMapper : Mapper<UpdatePayrollAdjustmentRequest, PayrollAdjustmentResponse, PayrollAdjustment>
{
    public override PayrollAdjustment UpdateEntity(UpdatePayrollAdjustmentRequest r, PayrollAdjustment adjustment)
    {
        adjustment.EmployeeId = r.EmployeeId;
        adjustment.AdjustmentType = r.AdjustmentType;
        adjustment.EarningComponentId = r.AdjustmentType == PayslipLineItemType.Earning ? r.ComponentId : null;
        adjustment.DeductionComponentId = r.AdjustmentType == PayslipLineItemType.Deduction ? r.ComponentId : null;
        adjustment.Amount = r.Amount;
        adjustment.Reason = r.Reason;
        adjustment.AttributionDate = r.AttributionDate;
        adjustment.PayPeriodStart = r.PayPeriodStart;
        adjustment.PayPeriodEnd = r.PayPeriodEnd;

        return adjustment;
    }

    public override PayrollAdjustmentResponse FromEntity(PayrollAdjustment e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            EmployeeId = e.EmployeeId,
            EmployeeCode = e.Employee.EmployeeCode,
            EmployeeName = e.Employee.User is { } user ? user.FirstName + " " + user.LastName : string.Empty,
            BranchId = e.BranchId,
            BranchName = e.BranchName,
            DepartmentId = e.DepartmentId,
            DepartmentName = e.DepartmentName,
            AdjustmentType = e.AdjustmentType,
            ComponentId = e.AdjustmentType == PayslipLineItemType.Earning
                              ? e.EarningComponentId!.Value
                              : e.DeductionComponentId!.Value,
            ComponentName = e.AdjustmentType == PayslipLineItemType.Earning
                                ? e.EarningComponent?.DisplayName ?? string.Empty
                                : e.DeductionComponent?.DeductionName ?? string.Empty,
            Amount = e.Amount,
            Reason = e.Reason,
            AttributionDate = e.AttributionDate,
            PayPeriodStart = e.PayPeriodStart,
            PayPeriodEnd = e.PayPeriodEnd,
            ConcurrencyToken = e.xmin.ToString()
        };
}