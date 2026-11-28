using System.Linq.Expressions;
using Seyal.Domain.Entities;

namespace Seyal.Features.Payroll.PayDeductions;

[ApiResource("PayDeductions")]
public class PayDeductionResponse
{
    public static Expression<Func<PayDeduction, PayDeductionResponse>> Projection { get; } = deduction => new()
    {
        DeletedAt = deduction.DeletedAt,
        Id = deduction.Id,
        EmployeeId = deduction.EmployeeId,
        EmployeeCode = deduction.Employee.EmployeeCode,
        EmployeeName = deduction.Employee.User.FirstName + " " + deduction.Employee.User.LastName,
        BranchId = deduction.BranchId,
        BranchName = deduction.BranchName,
        DepartmentId = deduction.DepartmentId,
        DepartmentName = deduction.DepartmentName,
        Date = deduction.Date,
        Days = deduction.Days,
        Reason = deduction.Reason,
        IsRevoked = deduction.IsRevoked,
        RevokedAt = deduction.RevokedAt,
        RevocationReason = deduction.RevocationReason,
        RevokedById = deduction.RevokedById,
        RevokedByName = deduction.RevokedBy != null
                            ? deduction.RevokedBy.User.FirstName + " " + deduction.RevokedBy.User.LastName
                            : null,
        ConcurrencyToken = deduction.xmin.ToString()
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
    public DateOnly Date { get; set; }
    public decimal Days { get; set; }
    public string? Reason { get; set; }

    [ApiField(Label = "Revoked")]
    public bool IsRevoked { get; set; }

    public DateTime? RevokedAt { get; set; }
    public string? RevocationReason { get; set; }
    public Guid? RevokedById { get; set; }
    public string? RevokedByName { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}