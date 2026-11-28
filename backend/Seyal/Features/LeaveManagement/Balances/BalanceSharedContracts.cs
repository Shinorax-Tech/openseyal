using Seyal.Domain.Enums;
using Seyal.Features.Common;

namespace Seyal.Features.LeaveManagement.Balances;

[ApiResource("LeaveBalances")]
public class EmployeeBalanceResponse
{
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }

    [ApiField(Ignore = true)]
    public bool CanEdit { get; set; }

    [ApiField(Ignore = true)]
    public RecordActionDenialCode? EditDenialReason { get; set; }

    [ApiField(Ignore = true)]
    public bool CanDelete { get; set; }

    [ApiField(Ignore = true)]
    public bool CanRestore { get; set; }

    [ApiField(Ignore = true)]
    public RecordActionDenialCode? DeleteDenialReason { get; set; }

    [ApiField(Ignore = true)]
    public RecordActionDenialCode? RestoreDenialReason { get; set; }

    public Guid EmployeeId { get; set; }
    public string? EmployeeCode { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public LeaveType LeaveType { get; set; }
    public decimal AccruedBalance { get; set; }
    public decimal PendingDays { get; set; }
    public decimal AvailableBalance => AccruedBalance - PendingDays;

    public string ConcurrencyToken { get; set; } = string.Empty;
}