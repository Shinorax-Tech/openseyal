using System.Linq.Expressions;
using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;

namespace Seyal.Features.Payroll.SalaryRevisions;

public class SalaryRevisionComponentDto
{
    public Guid ComponentId { get; set; }
    public string? ComponentName { get; set; }
    public PayslipLineItemType ComponentType { get; set; }
    public ComponentValueType CalculationType { get; set; }
    public decimal Value { get; set; }
}

internal static class SalaryRevisionResponseNames
{
    public static async Task PopulateAsync(AppDbContext db,
                                           IEnumerable<SalaryRevisionResponse> responses,
                                           CancellationToken ct)
    {
        var items = responses.SelectMany(r => r.Components).ToList();
        var earningIds = items.Where(c => c.ComponentType == PayslipLineItemType.Earning)
                              .Select(c => c.ComponentId).Distinct().ToArray();
        var deductionIds = items.Where(c => c.ComponentType == PayslipLineItemType.Deduction)
                                .Select(c => c.ComponentId).Distinct().ToArray();
        var earningNames = await db.EarningComponents.IgnoreQueryFilters(["SoftDelete"])
                                   .Where(c => earningIds.Contains(c.Id))
                                   .ToDictionaryAsync(c => c.Id, c => c.DisplayName, ct);
        var deductionNames = await db.DeductionComponents.IgnoreQueryFilters(["SoftDelete"])
                                     .Where(c => deductionIds.Contains(c.Id))
                                     .ToDictionaryAsync(c => c.Id, c => c.DeductionName, ct);

        foreach (var item in items)
        {
            item.ComponentName = item.ComponentType switch
            {
                PayslipLineItemType.Earning when earningNames.TryGetValue(item.ComponentId, out var name) => name,
                PayslipLineItemType.Deduction when deductionNames.TryGetValue(item.ComponentId, out var name) => name,
                _ => null
            };
        }
    }
}

[ApiResource("SalaryRevisions")]
public class SalaryRevisionResponse
{
    public static Expression<Func<SalaryRevision, SalaryRevisionResponse>> Projection { get; } = e => new()
    {
        DeletedAt = e.DeletedAt,
        Id = e.Id,
        EmployeeId = e.EmployeeId,
        EmployeeCode = e.Employee.EmployeeCode,
        EmployeeName = e.Employee.User.FirstName + " " + e.Employee.User.LastName,
        BranchId = e.BranchId,
        BranchName = e.BranchName,
        DepartmentId = e.DepartmentId,
        DepartmentName = e.DepartmentName,
        EffectiveFrom = e.EffectiveFrom,
        PayoutMonth = e.PayoutMonth,
        PreviousCtc = e.PreviousCtc,
        RevisedCtc = e.RevisedCtc,
        ChangeInPercentage = e.ChangeInPercentage,
        RevisionStatus = e.RevisionStatus,
        Components = MapComponents(e.Components),
        ConcurrencyToken = e.xmin.ToString()
    };

    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string? EmployeeCode { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public DateOnly EffectiveFrom { get; set; }

    /// <summary>Calendar month for retroactive arrears, matched against the regular payroll pay date.</summary>
    public DateOnly PayoutMonth { get; set; }

    public decimal PreviousCtc { get; set; }
    public decimal RevisedCtc { get; set; }
    public RevisionStatus RevisionStatus { get; set; }

    [ApiField(Label = "Change (%)")]
    public decimal ChangeInPercentage { get; set; }

    public List<SalaryRevisionComponentDto> Components { get; set; } = [];

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;

    // Converted JSON lists are materialized by EF; map them only in the final projection.
    private static List<SalaryRevisionComponentDto> MapComponents(List<SalaryRevisionComponentSnapshot> items)
        => items.Select(c => new SalaryRevisionComponentDto
        {
            ComponentId = c.ComponentId,
            ComponentType = c.ComponentType,
            CalculationType = c.CalculationType,
            Value = c.Value
        }).ToList();
}

public class CreateSalaryRevisionRequest : ISalaryRevisionInput
{
    public Guid EmployeeId { get; set; }
    public DateOnly EffectiveFrom { get; set; }

    /// <summary>Calendar month for retroactive arrears, matched against the regular payroll pay date.</summary>
    public DateOnly PayoutMonth { get; set; }

    public decimal RevisedCtc { get; set; }
    public List<SalaryRevisionComponentDto> Components { get; set; } = [];
}

public class UpdateSalaryRevisionRequest : ISalaryRevisionInput
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public DateOnly EffectiveFrom { get; set; }

    /// <summary>Calendar month for retroactive arrears, matched against the regular payroll pay date.</summary>
    public DateOnly PayoutMonth { get; set; }

    public decimal RevisedCtc { get; set; }
    public List<SalaryRevisionComponentDto> Components { get; set; } = [];
}

internal static class SalaryRevisionComponentRules
{
    internal const string SupportedComponentsMessage = "Use earnings or flat-amount deductions for salary revisions.";

    internal static bool IsSupported(PayslipLineItemType componentType, ComponentValueType calculationType)
        => componentType == PayslipLineItemType.Earning ||
           (componentType == PayslipLineItemType.Deduction && calculationType == ComponentValueType.FlatAmount);
}

public class SalaryRevisionComponentValidator : Validator<SalaryRevisionComponentDto>
{
    public SalaryRevisionComponentValidator()
    {
        RuleFor(x => x.ComponentId).NotEmpty();
        RuleFor(x => x.ComponentType).IsInEnum();
        RuleFor(x => x.CalculationType).IsInEnum();
        RuleFor(x => x.CalculationType)
            .Must((component, calculationType) => SalaryRevisionComponentRules.IsSupported(
                component.ComponentType,
                calculationType))
            .WithMessage(SalaryRevisionComponentRules.SupportedComponentsMessage);
        RuleFor(x => x.Value).GreaterThanOrEqualTo(0);
    }
}

public class CreateSalaryRevisionValidator : Validator<CreateSalaryRevisionRequest>
{
    public CreateSalaryRevisionValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        Include(new SalaryRevisionRules<CreateSalaryRevisionRequest>());
    }
}

public class UpdateSalaryRevisionValidator : Validator<UpdateSalaryRevisionRequest>
{
    public UpdateSalaryRevisionValidator()
    {
        Include(new SalaryRevisionRules<UpdateSalaryRevisionRequest>());
    }
}

internal interface ISalaryRevisionInput
{
    DateOnly EffectiveFrom { get; }
    DateOnly PayoutMonth { get; }
    decimal RevisedCtc { get; }
    List<SalaryRevisionComponentDto> Components { get; }
}

internal sealed class SalaryRevisionRules<T> : AbstractValidator<T> where T : ISalaryRevisionInput
{
    public SalaryRevisionRules()
    {
        RuleFor(x => x.PayoutMonth).NotEmpty()
                                   .Must((revision, payoutMonth) =>
                                       payoutMonth.Year > revision.EffectiveFrom.Year ||
                                       (payoutMonth.Year == revision.EffectiveFrom.Year &&
                                        payoutMonth.Month >= revision.EffectiveFrom.Month))
                                   .WithMessage("PayoutMonth must be in or after the effective month.");
        RuleFor(x => x.RevisedCtc).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Components).NotEmpty().WithMessage("At least one salary component is required.");
        RuleForEach(x => x.Components).SetValidator(new SalaryRevisionComponentValidator());
    }
}