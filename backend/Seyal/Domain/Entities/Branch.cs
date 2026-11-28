using Seyal.Domain.Entities.Notifications;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities;

public class Branch : BaseEntity, ICanSoftDelete, IOrgScoped
{
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public bool IsHq { get; set; }
    public string? Timezone { get; set; }
    public CurrencyCode? Currency { get; set; }
    public Guid? WorkWeekProfileId { get; set; }

    public string EmployeeCodePattern { get; set; } = "{BRANCH_CODE}-{SEQ:4}";

    public NotificationPreferences NotificationOverrides { get; set; } = new();

    public Organization Organization { get; set; } = null!;
    public Address? Address { get; set; }
    public AttendancePolicy? AttendancePolicy { get; set; }
    public WorkWeekProfile? WorkWeekProfile { get; set; }
    public BranchEmployeeCodeSequence? EmployeeCodeSequence { get; set; }

    public ICollection<Department> Departments { get; set; } = [];
    public ICollection<EmployeeAssignment> Assignments { get; set; } = [];
    public ICollection<PublicHoliday> PublicHolidays { get; set; } = [];
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
    Guid? IOrgScoped.BranchId => Id;
}