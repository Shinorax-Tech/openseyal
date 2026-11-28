using System.Linq.Expressions;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;

namespace Seyal.Features.Payroll.Payslips;

public class PayslipLineItemDto
{
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public Guid? ReferenceComponentId { get; set; }
    public string ComponentName { get; set; } = string.Empty;
    public PayslipLineItemType ComponentType { get; set; }
    public decimal Amount { get; set; }
    public bool IsArrears { get; set; }
    public decimal YtdAmount { get; set; }
}

[ApiResource("PaySlips")]
public class PayslipResponse
{
    public CurrencyCode Currency { get; set; } = CurrencyCode.XXX;
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public Guid? PayrollRunId { get; set; }
    public Guid EmployeeId { get; set; }
    public string? EmployeeCode { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public Guid SalaryId { get; set; }
    public DateOnly SalaryEffectiveFrom { get; set; }
    public Guid? BankDetailId { get; set; }
    public string? BankName { get; set; }
    public DateOnly? PayrollRunPeriodStart { get; set; }
    public DateOnly? PayrollRunPeriodEnd { get; set; }

    public DateOnly PayPeriodStart { get; set; }
    public DateOnly PayPeriodEnd { get; set; }
    public PayslipStatus Status { get; set; }

    public decimal AppliedDivisor { get; set; }
    public decimal TotalLopDays { get; set; }

    public decimal GrossPay { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal NetPay { get; set; }
    public List<PayslipLineItemDto>? LineItems { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;

    public static Expression<Func<PaySlip, PayslipResponse>> Projection(IQueryable<Branch> branches,
                                                                        bool includeDetails = true)
        => e => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            PayrollRunId = e.PayrollRunId,
            EmployeeId = e.EmployeeId,
            EmployeeCode = e.Employee.EmployeeCode,
            EmployeeName = e.Employee.User.FirstName + " " + e.Employee.User.LastName,
            BranchId = e.BranchId,
            Currency = branches.Where(b => b.Id == e.BranchId).Select(b => b.Currency).FirstOrDefault() ??
                       CurrencyCode.XXX,
            BranchName = e.BranchName,
            DepartmentId = e.DepartmentId,
            DepartmentName = e.DepartmentName,
            SalaryId = e.SalaryId,
            SalaryEffectiveFrom = e.Salary.EffectiveFrom,
            BankDetailId = e.BankDetailId,
            BankName = e.BankDetail != null ? e.BankDetail.BankName : null,
            PayrollRunPeriodStart = e.PayrollRun != null ? e.PayrollRun.PayPeriodStart : null,
            PayrollRunPeriodEnd = e.PayrollRun != null ? e.PayrollRun.PayPeriodEnd : null,
            PayPeriodStart = e.PayPeriodStart,
            PayPeriodEnd = e.PayPeriodEnd,
            Status = e.Status,
            AppliedDivisor = e.AppliedDivisor,
            TotalLopDays = e.TotalLopDays,
            GrossPay = e.GrossPay,
            TotalDeductions = e.TotalDeductions,
            NetPay = e.NetPay,
            LineItems = includeDetails
                            ? e.LineItems.Select(li => new PayslipLineItemDto
                            {
                                DeletedAt = li.DeletedAt,
                                Id = li.Id,
                                ReferenceComponentId = li.ReferenceComponentId,
                                ComponentName = li.ComponentName,
                                ComponentType = li.ComponentType,
                                Amount = li.Amount,
                                IsArrears = li.IsArrears,
                                YtdAmount = li.YtdAmount
                            }).ToList()
                            : null,
            ConcurrencyToken = e.xmin.ToString()
        };
}