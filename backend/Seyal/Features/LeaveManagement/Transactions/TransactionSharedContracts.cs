using Seyal.Domain.Enums;

namespace Seyal.Features.LeaveManagement.Transactions;

[ApiResource("LeaveTransactions")]
public class LeaveTransactionResponse
{
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string? EmployeeCode { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public LeaveType LeaveType { get; set; }
    public LeaveTransactionType Type { get; set; }
    public decimal Change { get; set; }
    public Guid? ReferenceId { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; }
}