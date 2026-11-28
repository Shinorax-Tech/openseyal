using System.Text.Json.Serialization;
using Seyal.Domain.Enums;

namespace Seyal.Features.Attendance.Timeline;

public sealed class AttendanceTimelineResponse
{
    public DateTime GeneratedAt { get; set; }
    public string DisplayTimezone { get; set; } = "UTC";
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public int Count { get; set; }
    public List<EmployeeTimeline> Data { get; set; } = [];
}

public sealed class EmployeeTimeline
{
    [ApiField(Sortable = true)]
    public Guid EmployeeId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? EmployeeCode { get; set; }

    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";

    [ApiField(Filterable = false, Sortable = false), JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ProfileImageUrl { get; set; }

    public List<AttendanceTimelineDay> Days { get; set; } = [];
}

public sealed class AttendanceTimelineDay
{
    public DateOnly Date { get; set; }
    public string Timezone { get; set; } = "UTC";
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = "";

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public Guid? DepartmentId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? DepartmentName { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public Guid? TimesheetId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public AttendanceStatus? AttendanceStatus { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public decimal? HoursObserved { get; set; }

    public AttendanceTimelineSchedule Schedule { get; set; } = new();
    public AttendanceTimelineSummary Summary { get; set; } = new();
    public List<AttendanceTimelineSession>? Sessions { get; set; }
}

[ApiResource("AttendanceTimelineSchedules", Operations = ApiOps.Read)]
public sealed class AttendanceTimelineSchedule
{
    public AttendanceScheduleKind Kind { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public Guid? ShiftId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? ShiftName { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? ExpectedMinutes { get; set; }

    public List<AttendanceWorkingInterval> WorkingPeriods { get; set; } = [];
}

public sealed record AttendanceWorkingInterval(DateTime StartAt, DateTime EndAt);

public sealed class AttendanceTimelineSummary
{
    public int CompletedMinutes { get; set; }
    public int ActiveMinutes { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? CompletedOutsideScheduleMinutes { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? ActiveOutsideScheduleMinutes { get; set; }

    public bool HasActiveSession { get; set; }
    public bool HasErrors { get; set; }
}

[ApiResource("AttendanceTimelineSessions", Operations = ApiOps.Read)]
public sealed class AttendanceTimelineSession
{
    public Guid Id { get; set; }
    public DateOnly WorkDate { get; set; }
    public string Timezone { get; set; } = "UTC";
    public DateTime CheckIn { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DateTime? CheckOut { get; set; }

    public int CompletedMinutes { get; set; }
    public int ActiveMinutes { get; set; }
    public AttendanceSessionState State { get; set; }
    public List<AttendanceTimelineIssue> Issues { get; set; } = [];
}

[ApiResource("AttendanceTimelineIssues", Operations = ApiOps.Read)]
public sealed record AttendanceTimelineIssue(AttendanceSessionIssueCode Code, string Message);