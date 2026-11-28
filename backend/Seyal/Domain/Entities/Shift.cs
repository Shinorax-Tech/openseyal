namespace Seyal.Domain.Entities;

public class Shift : BaseEntity, ICanSoftDelete, IOrgScoped
{
    public Branch? Branch { get; set; }

    public string Name { get; set; } = string.Empty;

    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }

    public List<ShiftWorkingPeriod> WorkingPeriods { get; set; } = [];
    public int? ExpectedMinutes { get; set; }
    public int CheckoutGraceMinutes { get; set; } = 120;
    public int MaximumOpenMinutes { get; set; } = 1440;
    public List<ShiftScheduleVersion> ScheduleVersions { get; set; } = [];

    public int GracePeriodMinutes { get; set; } = 0;
    public bool IsFlexibleHours { get; set; }
    public bool IsRemoteAllowed { get; set; }

    public Organization Organization { get; set; } = null!;
    public ICollection<EmployeeAssignment> Assignments { get; set; } = [];
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? BranchId { get; set; }
}