using System.Linq.Expressions;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;

namespace Seyal.Features.Payroll.Components.Deductions;

[ApiResource("DeductionComponents")]
public class DeductionComponentResponse
{
    public static Expression<Func<DeductionComponent, DeductionComponentResponse>> Projection { get; } = c => new()
    {
        DeletedAt = c.DeletedAt,
        Id = c.Id,
        DeductionName = c.DeductionName,
        DeductionType = c.DeductionType,
        IsRecurring = c.IsRecurring,
        IsPreTax = c.IsPreTax,
        IsUserConfigurable = c.IsUserConfigurable,
        Status = c.Status,
        ConcurrencyToken = c.xmin.ToString()
    };

    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public string DeductionName { get; set; } = string.Empty;
    public DeductionType DeductionType { get; set; }

    [ApiField(Label = "Recurring")]
    public bool IsRecurring { get; set; }

    [ApiField(Label = "Pre-Tax")]
    public bool IsPreTax { get; set; }

    [ApiField(Label = "User Configurable")]
    public bool IsUserConfigurable { get; set; }

    public ComponentStatus Status { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}