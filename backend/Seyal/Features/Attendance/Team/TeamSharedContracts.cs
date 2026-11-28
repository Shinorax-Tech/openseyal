using Seyal.Domain.Enums;

namespace Seyal.Features.Attendance.Team;

public class GetTeamLivePresenceRequest : GridifyQuery
{
    [QueryParam]
    public DateOnly? Date { get; set; }
}

[ApiResource("TeamLivePresence", Operations = ApiOps.Read)]
public class TeamLivePresenceResponse
{
    public Guid EmployeeId { get; set; }
    public string? EmployeeCode { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string? ProfileImageUrl { get; set; }

    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }

    public string? ShiftName { get; set; }
    public TimeOnly? ShiftStartTime { get; set; }
    public TimeOnly? ShiftEndTime { get; set; }

    public bool IsClockedIn { get; set; }
    public Guid? ActiveSessionId { get; set; }
    public DateTime? FirstCheckInToday { get; set; }
    public DateTime? LastCheckOutToday { get; set; }
    public int TotalMinutesWorkedToday { get; set; }
    public decimal TotalHoursWorkedToday { get; set; }
    public decimal? HoursObservedToday { get; set; }
    public AttendanceStatus Status { get; set; }

    public LocationTrackingMode TrackingMode { get; set; }
    public bool HasGpsRoute { get; set; }
}