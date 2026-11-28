using FluentValidation;
using Seyal.Domain.Enums;

namespace Seyal.Features.Payroll.Statutory.LabourWelfareFund;

[ApiResource("LabourWelfareFundConfigurations")]
public class LwfResponse
{
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public string State { get; set; } = string.Empty;
    public string StateCode { get; set; } = string.Empty;
    public decimal EmployeeContributionAmount { get; set; }
    public decimal EmployerContributionAmount { get; set; }
    public StatutoryDeductionCycle DeductionCycle { get; set; }
    public ComponentStatus Status { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}

public class CreateLwfRequest : ILwfInput
{
    public string State { get; set; } = string.Empty;
    public string StateCode { get; set; } = string.Empty;
    public decimal EmployeeContributionAmount { get; set; }
    public decimal EmployerContributionAmount { get; set; }
    public StatutoryDeductionCycle DeductionCycle { get; set; }
    public ComponentStatus Status { get; set; } = ComponentStatus.Active;
}

public class UpdateLwfRequest : ILwfInput
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public string State { get; set; } = string.Empty;
    public string StateCode { get; set; } = string.Empty;
    public decimal EmployeeContributionAmount { get; set; }
    public decimal EmployerContributionAmount { get; set; }
    public StatutoryDeductionCycle DeductionCycle { get; set; }
    public ComponentStatus Status { get; set; }
}

public class CreateLwfValidator : Validator<CreateLwfRequest>
{
    public CreateLwfValidator()
    {
        Include(new LwfRules<CreateLwfRequest>());
    }
}

public class UpdateLwfValidator : Validator<UpdateLwfRequest>
{
    public UpdateLwfValidator()
    {
        Include(new LwfRules<UpdateLwfRequest>());
    }
}

internal interface ILwfInput
{
    string State { get; }
    string StateCode { get; }
    decimal EmployeeContributionAmount { get; }
    decimal EmployerContributionAmount { get; }
    StatutoryDeductionCycle DeductionCycle { get; }
    ComponentStatus Status { get; }
}

internal sealed class LwfRules<T> : AbstractValidator<T> where T : ILwfInput
{
    public LwfRules()
    {
        RuleFor(x => x.State).NotEmpty().MaximumLength(100);
        RuleFor(x => x.StateCode).NotEmpty().MaximumLength(10);
        RuleFor(x => x.EmployeeContributionAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.EmployerContributionAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DeductionCycle).IsInEnum();
        RuleFor(x => x.Status).IsInEnum();
    }
}