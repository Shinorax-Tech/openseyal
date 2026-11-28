namespace Seyal.Domain.Enums;

public enum AttendanceTimelineDetail
{
    Summary,
    Sessions
}

public enum AttendanceScheduleKind
{
    Scheduled,
    Flexible,
    RestDay,
    Holiday,
    Leave,
    Unconfigured
}

public enum AttendanceSessionState
{
    Completed,
    Active,
    Error
}

public enum AttendanceSessionIssueCode
{
    OverlappingSessions,
    MultipleOpenSessions,
    InvalidInterval,
    MissingCheckout
}