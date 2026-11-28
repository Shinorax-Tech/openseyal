using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities;

public class ResignationRequest : ApprovalRequestBase
{
    [EmployeeHistoryDate]
    public DateOnly NoticeDate { get; set; }

    public DateOnly RequestedLastWorkingDay { get; set; }
    public DateOnly? ApprovedLastWorkingDay { get; set; }
    public int NoticePeriodDaysRequired { get; set; }
    public int NoticePeriodDaysServed { get; set; }
    public bool WaiveNoticeShortfall { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? EmployeeComments { get; set; }
    public ResignationStatus Status { get; set; } = ResignationStatus.Pending;

    public DateTime? WithdrawnAt { get; set; }
    public string? WithdrawalReason { get; set; }
    public DateTime? WithdrawalRequestedAt { get; set; }
    public Guid? WithdrawalReviewedById { get; set; }
    public Employee? WithdrawalReviewedBy { get; set; }
    public DateTime? WithdrawalReviewedAt { get; set; }
    public string? WithdrawalRejectedReason { get; set; }
    public Guid? EmployeeSeparationId { get; set; }
    public EmployeeSeparation? EmployeeSeparation { get; set; }
    public Organization Organization { get; set; } = null!;
}