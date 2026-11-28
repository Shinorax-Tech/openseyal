using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities;

public class AttendancePolicy : BaseEntity, ICanSoftDelete, IOrgScoped
{
    public decimal FullDayHours { get; set; } = 8m;
    public decimal HalfDayHours { get; set; } = 4m;
    public decimal? OvertimeHours { get; set; } = 0m;
    public PunchMethod AllowedPunchMethods { get; set; }
    public bool RequireLocationVerification { get; set; }
    public bool AllowEmployeeRegularization { get; set; }

    public LocationTrackingMode TrackingMode { get; set; } = LocationTrackingMode.None;
    public int? LocationPingIntervalMinutes { get; set; }
    public bool AutoCheckoutOnMissingPings { get; set; }

    public Organization Organization { get; set; } = null!;
    public Branch? Branch { get; set; }
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? BranchId { get; set; }
}