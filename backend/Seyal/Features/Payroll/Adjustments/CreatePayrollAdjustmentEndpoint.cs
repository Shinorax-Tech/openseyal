using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Adjustments;

public class CreatePayrollAdjustmentRequest
{
    public Guid EmployeeId { get; set; }
    public PayslipLineItemType AdjustmentType { get; set; }
    public Guid ComponentId { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateOnly AttributionDate { get; set; }
    public DateOnly PayPeriodStart { get; set; }
    public DateOnly PayPeriodEnd { get; set; }
}

public class CreatePayrollAdjustmentValidator : Validator<CreatePayrollAdjustmentRequest>
{
    public CreatePayrollAdjustmentValidator()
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

public class CreatePayrollAdjustmentEndpoint(AppDbContext dbContext,
                                             ICurrentUserService currentUser,
                                             IEmployeeAssignmentService assignments)
    : Endpoint<CreatePayrollAdjustmentRequest, PayrollAdjustmentResponse>
{
    public override void Configure()
    {
        Description(b => b.ClearDefaultProduces(200).Produces<PayrollAdjustmentResponse>(201));
        Post("");
        Group<PayrollAdjustmentGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.PayrollManage);
    }

    public override async Task HandleAsync(CreatePayrollAdjustmentRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var employeeExists =
            await dbContext.Employees
                           .AuthorizeScopeAtDate(currentUser, AppPermissions.PayrollManage, req.AttributionDate)
                           .AnyAsync(e => e.Id == req.EmployeeId && e.OrganizationId == organizationId, ct);

        if (!employeeExists)
            throw new ApiException(400, "Employee not found.", "EmployeeId");

        if (req.AdjustmentType == PayslipLineItemType.Earning)
        {
            var earningExists = await dbContext.EarningComponents
                                               .AnyAsync(
                                                   c => c.Id == req.ComponentId &&
                                                        c.OrganizationId == organizationId &&
                                                        c.Status == ComponentStatus.Active,
                                                   ct);

            if (!earningExists)
                throw new ApiException(400, "Active earning component not found.", "ComponentId");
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
                throw new ApiException(400, "Active deduction component not found.", "ComponentId");
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        await assignments.LockAsync(organizationId, req.EmployeeId, ct);

        if (await PayrollAdjustmentPeriods.IsLockedAsync(
                dbContext,
                req.EmployeeId,
                req.PayPeriodStart,
                req.PayPeriodEnd,
                ct))
            throw new ApiException(409, "Cannot create an adjustment for a finalized payroll run period.");

        var adjustment = new PayrollAdjustment
        {
            OrganizationId = currentUser.OrganizationId!.Value,
            EmployeeId = req.EmployeeId,
            AdjustmentType = req.AdjustmentType,
            EarningComponentId = req.AdjustmentType == PayslipLineItemType.Earning ? req.ComponentId : null,
            DeductionComponentId = req.AdjustmentType == PayslipLineItemType.Deduction ? req.ComponentId : null,
            Amount = req.Amount,
            Reason = req.Reason,
            AttributionDate = req.AttributionDate,
            PayPeriodStart = req.PayPeriodStart,
            PayPeriodEnd = req.PayPeriodEnd
        };

        dbContext.PayrollAdjustments.Add(adjustment);
        await dbContext.SaveChangesAsync(ct);

        var responseDto = await dbContext.PayrollAdjustments.AsNoTracking()
                                         .Where(e => e.Id == adjustment.Id)
                                         .Select(
                                             PayrollAdjustmentResponse.Projection(
                                                 dbContext.Branches,
                                                 PayrollAdjustmentPeriods
                                                     .Finalized(dbContext)))
                                         .SingleAsync(ct);

        await transaction.CommitAsync(ct);
        await Send.CreatedAtAsync<GetPayrollAdjustmentEndpoint>(
            new { id = adjustment.Id },
            responseDto,
            cancellation: ct);
    }
}