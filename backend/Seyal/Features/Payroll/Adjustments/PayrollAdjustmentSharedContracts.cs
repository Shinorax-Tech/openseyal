using System.Linq.Expressions;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;

namespace Seyal.Features.Payroll.Adjustments;

[ApiResource("PayrollAdjustments")]
public class PayrollAdjustmentResponse
{
    public bool IsLocked { get; set; }
    public CurrencyCode Currency { get; set; } = CurrencyCode.XXX;
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string? EmployeeCode { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }

    public PayslipLineItemType AdjustmentType { get; set; }
    public Guid ComponentId { get; set; }
    public string ComponentName { get; set; } = string.Empty;

    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateOnly AttributionDate { get; set; }
    public DateOnly PayPeriodStart { get; set; }
    public DateOnly PayPeriodEnd { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;

    public static Expression<Func<PayrollAdjustment, PayrollAdjustmentResponse>> Projection(IQueryable<Branch> branches,
        IQueryable<PaySlip> finalizedPayslips)
        => a => new()
        {
            DeletedAt = a.DeletedAt,
            Id = a.Id,
            EmployeeId = a.EmployeeId,
            EmployeeCode = a.Employee.EmployeeCode,
            EmployeeName = a.Employee.User.FirstName + " " + a.Employee.User.LastName,
            BranchId = a.BranchId,
            Currency = branches.Where(b => b.Id == a.BranchId && b.OrganizationId == a.OrganizationId)
                               .Select(b => b.Currency).FirstOrDefault() ??
                       CurrencyCode.XXX,
            BranchName = a.BranchName,
            DepartmentId = a.DepartmentId,
            DepartmentName = a.DepartmentName,
            AdjustmentType = a.AdjustmentType,
            ComponentId = a.AdjustmentType == PayslipLineItemType.Earning
                              ? a.EarningComponentId!.Value
                              : a.DeductionComponentId!.Value,
            ComponentName = a.AdjustmentType == PayslipLineItemType.Earning
                                ? a.EarningComponent!.DisplayName
                                : a.DeductionComponent!.DeductionName,
            Amount = a.Amount,
            Reason = a.Reason,
            AttributionDate = a.AttributionDate,
            PayPeriodStart = a.PayPeriodStart,
            PayPeriodEnd = a.PayPeriodEnd,
            IsLocked = finalizedPayslips.Any(p => p.OrganizationId == a.OrganizationId &&
                                                  p.EmployeeId == a.EmployeeId &&
                                                  p.PayPeriodStart <= a.PayPeriodEnd &&
                                                  p.PayPeriodEnd >= a.PayPeriodStart),
            ConcurrencyToken = a.xmin.ToString()
        };
}