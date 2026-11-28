using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.PayDeductions;

/// <summary>Editable fields of an active pay deduction.</summary>
public sealed class UpdatePayDeductionRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public decimal? Days { get; set; }
    public string? Reason { get; set; }
}

public sealed class UpdatePayDeductionValidator : Validator<UpdatePayDeductionRequest>
{
    public UpdatePayDeductionValidator()
    {
        RuleFor(x => x)
            .Must(x => x.Days.HasValue || x.Reason != null)
            .WithMessage("Provide days or a reason to update.");
        RuleFor(x => x.Days)
            .GreaterThan(0).LessThanOrEqualTo(1)
            .PrecisionScale(3, 2, true);
        RuleFor(x => x.Reason).NotEmpty().When(x => x.Reason != null);
    }
}

public sealed class UpdatePayDeductionEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<UpdatePayDeductionRequest, PayDeductionResponse>
{
    public override void Configure()
    {
        Patch("{id}");
        Group<PayDeductionGroup>();
        Definition.RequirePermission(AppPermissions.PayDeductionsManage);
    }

    public override async Task HandleAsync(UpdatePayDeductionRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var query = dbContext.PayDeductions.AuthorizeScope(currentUser, AppPermissions.PayDeductionsManage)
                             .Where(d => d.Id == req.Id);
        var employeeId = await query.Select(d => (Guid?)d.EmployeeId).SingleOrDefaultAsync(ct);
        if (employeeId.HasValue)
            await PayDeductionCap.LockEmployeeAsync(dbContext, currentUser.OrganizationId!.Value, employeeId.Value, ct);

        var deduction = employeeId.HasValue ? await query.SingleOrDefaultAsync(ct) : null;

        if (deduction == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(deduction, req.IfMatch);

        if (deduction.IsRevoked)
            throw new ApiException(409, "A revoked pay deduction cannot be edited.");

        if (req.Days is { } days && days != deduction.Days)
        {
            var activeDays = await PayDeductionCap.GetActiveDaysAsync(
                                 dbContext,
                                 deduction.EmployeeId,
                                 deduction.Date,
                                 deduction.Id,
                                 ct);

            if (activeDays + days > 1m)
            {
                throw new ApiException(
                    409,
                    "The total active pay deduction for this date cannot exceed 1.0 day.",
                    "Days");
            }

            deduction.Days = days;
        }

        if (req.Reason != null)
            deduction.Reason = req.Reason;

        await dbContext.SaveChangesAsync(ct);
        var response = await dbContext.PayDeductions.Where(d => d.Id == deduction.Id)
                                      .Select(PayDeductionResponse.Projection).SingleAsync(ct);
        await transaction.CommitAsync(ct);
        await Send.OkAsync(response, ct);
    }
}