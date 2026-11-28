using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities;

public class EmployeeSeparation : BaseEntity, ICanSoftDelete, IHistoricalOrgStamped,
                                  IEmployeeDatedRecord
{
    public Guid? UpdatedById { get; set; }

    public SeparationType SeparationType { get; set; }
    public DateOnly? NoticeDate { get; set; }

    [EmployeeHistoryDate]
    public DateOnly LastWorkingDay { get; set; }

    public string Reason { get; set; } = string.Empty;

    public bool Pf { get; set; } = false;
    public bool SettlementDone { get; set; } = false;
    public DateOnly? SettlementDate { get; set; }

    public Organization Organization { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
    public Employee? UpdatedBy { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? DepartmentName { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public Guid OrganizationId { get; set; }
}