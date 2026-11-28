using System.Linq.Expressions;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;

namespace Seyal.Features.Payroll.Components.Reimbursements;

[ApiResource("ReimbursementComponents")]
public class ReimbursementComponentResponse
{
    public static Expression<Func<ReimbursementComponent, ReimbursementComponentResponse>> Projection { get; } = c
        => new()
        {
            DeletedAt = c.DeletedAt,
            Id = c.Id,
            DisplayName = c.DisplayName,
            ReimbursementType = c.ReimbursementType,
            MaxLimit = c.MaxLimit,
            CarryForwardOption = c.CarryForwardOption,
            IsIncludedInCtc = c.IsIncludedInCtc,
            IsIncludedInSalaryStructure = c.IsIncludedInSalaryStructure,
            IsFbpComponent = c.IsFbpComponent,
            IsOptIn = c.IsOptIn,
            Status = c.Status,
            ConcurrencyToken = c.xmin.ToString()
        };

    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public ReimbursementType ReimbursementType { get; set; }
    public decimal MaxLimit { get; set; }
    public CarryForwardOption CarryForwardOption { get; set; }

    [ApiField(Label = "Included in CTC")]
    public bool IsIncludedInCtc { get; set; }

    [ApiField(Label = "Included in Salary Structure")]
    public bool IsIncludedInSalaryStructure { get; set; }

    [ApiField(Label = "FBP Component")]
    public bool IsFbpComponent { get; set; }

    [ApiField(Label = "Opt-in Component")]
    public bool IsOptIn { get; set; }

    public ComponentStatus Status { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}