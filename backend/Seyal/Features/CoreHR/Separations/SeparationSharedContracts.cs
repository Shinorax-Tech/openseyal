using Seyal.Domain.Enums;
using Seyal.Features.Common;

namespace Seyal.Features.CoreHR.Separations;

[ApiResource("EmployeeSeparations")]
public class SeparationResponse
{
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }

    [ApiField(Ignore = true)]
    public bool CanEdit { get; set; }

    [ApiField(Ignore = true)]
    public RecordActionDenialCode? EditDenialReason { get; set; }

    public Guid EmployeeId { get; set; }
    public string? EmployeeCode { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public SeparationType SeparationType { get; set; }
    public DateOnly? NoticeDate { get; set; }
    public DateOnly LastWorkingDay { get; set; }
    public string Reason { get; set; } = string.Empty;

    [ApiField(Label = "PF Eligible")]
    public bool Pf { get; set; }

    public bool SettlementDone { get; set; }
    public DateOnly? SettlementDate { get; set; }

    public Guid? UpdatedById { get; set; }
    public string? UpdatedByName { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}