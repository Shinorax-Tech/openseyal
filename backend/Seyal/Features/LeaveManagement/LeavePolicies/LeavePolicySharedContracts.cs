using System.Linq.Expressions;
using FluentValidation;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

public class GetLeavePolicyRequest
{
    public Guid Id { get; set; }

    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class DeleteLeavePolicyRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class RestoreLeavePolicyRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

[ApiResource("LeavePolicies")]
public class LeavePolicyResponse
{
    public static Expression<Func<LeavePolicy, LeavePolicyResponse>> Projection { get; } = p => new()
    {
        DeletedAt = p.DeletedAt,
        Id = p.Id,
        BranchId = p.BranchId,
        BranchName = p.Branch == null ? null : p.Branch.Name,
        Type = p.Type,
        AccrualRate = p.AccrualRate,
        Frequency = p.Frequency,
        MaxBalance = p.MaxBalance,
        MaxCarryForward = p.MaxCarryForward,
        ResetMonth = p.ResetMonth,
        CreatedAt = p.CreatedAt,
        ConcurrencyToken = p.xmin.ToString()
    };

    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public LeavePolicyType Type { get; set; }
    public decimal AccrualRate { get; set; }
    public AccrualFrequency Frequency { get; set; }
    public decimal MaxBalance { get; set; }
    public decimal MaxCarryForward { get; set; }
    public int ResetMonth { get; set; } = 1;

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
}

public class CreateLeavePolicyRequest : ILeavePolicyInput
{
    public Guid? BranchId { get; set; }
    public LeavePolicyType Type { get; set; }
    public decimal AccrualRate { get; set; }
    public AccrualFrequency Frequency { get; set; }
    public decimal MaxBalance { get; set; }
    public decimal MaxCarryForward { get; set; }
    public int ResetMonth { get; set; } = 1;
}

public class UpdateLeavePolicyRequest : ILeavePolicyInput
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Guid? BranchId { get; set; }
    public LeavePolicyType Type { get; set; }
    public decimal AccrualRate { get; set; }
    public AccrualFrequency Frequency { get; set; }
    public decimal MaxBalance { get; set; }
    public decimal MaxCarryForward { get; set; }
    public int ResetMonth { get; set; } = 1;
}

public class CreateLeavePolicyValidator : Validator<CreateLeavePolicyRequest>
{
    public CreateLeavePolicyValidator()
    {
        Include(new LeavePolicyRules<CreateLeavePolicyRequest>());
    }
}

public class UpdateLeavePolicyValidator : Validator<UpdateLeavePolicyRequest>
{
    public UpdateLeavePolicyValidator()
    {
        Include(new LeavePolicyRules<UpdateLeavePolicyRequest>());
    }
}

internal interface ILeavePolicyInput
{
    LeavePolicyType Type { get; }
    AccrualFrequency Frequency { get; }
    int ResetMonth { get; }
    decimal AccrualRate { get; }
    decimal MaxBalance { get; }
    decimal MaxCarryForward { get; }
}

internal sealed class LeavePolicyRules<T> : AbstractValidator<T> where T : ILeavePolicyInput
{
    public LeavePolicyRules()
    {
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Frequency).IsInEnum();
        RuleFor(x => x.ResetMonth).InclusiveBetween(1, 12);
        RuleFor(x => x.AccrualRate).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MaxBalance).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MaxCarryForward).GreaterThanOrEqualTo(0);
    }
}