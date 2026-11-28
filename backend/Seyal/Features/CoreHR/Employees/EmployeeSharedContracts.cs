using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Addresses;
using Seyal.Features.CoreHR.BankDetails;
using Seyal.Features.CoreHR.Contacts;

namespace Seyal.Features.CoreHR.Employees;

public class SeparationDetailsDto
{
    public DateTime? DeletedAt { get; set; }
    public Guid? Id { get; set; }
    public SeparationType SeparationType { get; set; }
    public DateOnly? NoticeDate { get; set; }
    public DateOnly LastWorkingDay { get; set; }
    public string Reason { get; set; } = string.Empty;
    public bool SettlementDone { get; set; }
    public DateOnly? SettlementDate { get; set; }
}

[ApiResource("Employees")]
public class EmployeeResponse
{
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string? EmployeeCode { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public List<string> Roles { get; set; } = [];
    public List<RoleAssignmentResponse> RoleAssignments { get; set; } = [];

    [ApiField(Filterable = false, Sortable = false)]
    public string? ProfileImageUrl { get; set; }

    [ApiField(Ignore = true)]
    public string? ProfileImageConcurrencyToken { get; set; }

    public Guid? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }

    public Guid? DesignationId { get; set; }
    public string? DesignationTitle { get; set; }

    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }

    public List<SupervisorSummary> Supervisors { get; set; } = [];

    public Guid? WorkWeekProfileId { get; set; }
    public string? WorkWeekProfileName { get; set; }

    public Guid? ShiftId { get; set; }
    public string? ShiftName { get; set; }

    public int NumberOfChildren { get; set; }

    [ApiField(Label = "Specially Abled")]
    public bool IsSpeciallyAbled { get; set; }

    public DateOnly? DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public string? MaritalStatus { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactPhone { get; set; }

    public EmployeeStatus Status { get; set; }
    public DateOnly JoinedAt { get; set; }
    public DateOnly? ExitDate { get; set; }

    [ApiField(Filterable = false, Sortable = false)]
    public ContactDto? Contact { get; set; }

    [ApiField(Filterable = false, Sortable = false)]
    public AddressDto? Address { get; set; }

    [ApiField(Filterable = false, Sortable = false)]
    public BankDetailDto? BankDetail { get; set; }

    [ApiField(Filterable = false, Sortable = false)]
    public SeparationDetailsDto? SeparationDetails { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}