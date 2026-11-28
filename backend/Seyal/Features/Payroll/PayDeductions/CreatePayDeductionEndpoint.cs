using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Services;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.PayDeductions;

public class CreatePayDeductionRequest
{
    public Guid EmployeeId { get; set; }
    public DateOnly Date { get; set; }
    public decimal Days { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class CreatePayDeductionValidator : Validator<CreatePayDeductionRequest>
{
    public CreatePayDeductionValidator()
    {
        RuleFor(x => x.Days)
            .GreaterThan(0).WithMessage("Days must be greater than 0.")
            .LessThanOrEqualTo(1).WithMessage("Days cannot exceed 1.0 for a single record.")
            .PrecisionScale(3, 2, true);

        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Reason for Pay Deduction is required.");
    }
}

public class CreatePayDeductionEndpoint(AppDbContext dbContext,
                                        ICurrentUserService currentUser,
                                        IEmployeeAssignmentService assignments)
    : Endpoint<CreatePayDeductionRequest, PayDeductionResponse>
{
    public override void Configure()
    {
        Description(b => b.ClearDefaultProduces(200).Produces<PayDeductionResponse>(201));
        Post("");
        Group<PayDeductionGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
        Definition.RequirePermission(AppPermissions.PayDeductionsManage);
    }

    public override async Task HandleAsync(CreatePayDeductionRequest req, CancellationToken ct)
    {
        var assignment =
            await assignments.ResolveAsync(currentUser.OrganizationId!.Value, req.EmployeeId, req.Date, ct) ??
            throw new ApiException(
                409,
                "A valid employee assignment is required for this transaction date.");
        currentUser.EnsureScope(AppPermissions.PayDeductionsManage, assignment.BranchId, assignment.DepartmentId);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        await PayDeductionCap.LockEmployeeAsync(dbContext, currentUser.OrganizationId!.Value, req.EmployeeId, ct);
        var existingDeductionDays =
            await PayDeductionCap.GetActiveDaysAsync(dbContext, req.EmployeeId, req.Date, null, ct);

        if (existingDeductionDays + req.Days > 1.0m)
        {
            throw new ApiException(
                400,
                $"The total Pay Deduction for {req.Date} cannot exceed 1.0 day. Current active: {existingDeductionDays}.");
        }

        var deduction = new PayDeduction
        {
            OrganizationId = currentUser.OrganizationId!.Value,
            EmployeeId = req.EmployeeId,
            Date = req.Date,
            Days = req.Days,
            Reason = req.Reason
        };

        dbContext.PayDeductions.Add(deduction);
        await dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        await new PayDeductionCreatedEvent
        {
            OrganizationId = deduction.OrganizationId,
            BranchId = deduction.BranchId,
            EmployeeId = deduction.EmployeeId,
            DeductionId = deduction.Id,
            Date = deduction.Date,
            Days = deduction.Days,
            Reason = deduction.Reason ?? string.Empty
        }.PublishAsync(Mode.WaitForNone, CancellationToken.None);

        var responseDto = await dbContext.PayDeductions.AsNoTracking()
                                         .Where(e => e.Id == deduction.Id)
                                         .Select(PayDeductionResponse.Projection)
                                         .SingleAsync(ct);

        await Send.CreatedAtAsync<GetPayDeductionEndpoint>(new { id = deduction.Id }, responseDto, cancellation: ct);
    }
}