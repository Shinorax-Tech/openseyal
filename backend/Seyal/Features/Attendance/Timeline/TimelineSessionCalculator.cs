using Seyal.Domain.Entities;
using Seyal.Domain.Enums;

namespace Seyal.Features.Attendance.Timeline;

public static class TimelineSessionCalculator
{
    public static AttendanceTimelineSummary Summarize(IReadOnlyList<AttendanceSession> owned,
                                                      AttendanceTimelineSchedule schedule,
                                                      IReadOnlyList<AttendanceTimelineSession> responses,
                                                      DateTime now,
                                                      IReadOnlyList<AttendanceSession>? peers = null)
    {
        var closed = TimelineIntervals.Union(
            owned.Where(s => s.CheckOut > s.CheckIn)
                 .Select(s => new AttendanceWorkingInterval(s.CheckIn, s.CheckOut!.Value)));
        var allClosed = (peers ?? owned).Where(s => s.CheckOut > s.CheckIn)
                                        .Select(s => new AttendanceWorkingInterval(s.CheckIn, s.CheckOut!.Value));
        var active = TimelineIntervals.Except(
            owned.Where(s => s.CheckOut == null && s.CheckIn < now)
                 .Select(s => new AttendanceWorkingInterval(s.CheckIn, now)),
            allClosed);
        var known = schedule.Kind is AttendanceScheduleKind.Scheduled or
                                     AttendanceScheduleKind.RestDay or
                                     AttendanceScheduleKind.Holiday ||
                    (schedule.Kind == AttendanceScheduleKind.Leave && schedule.ExpectedMinutes == 0) ||
                    schedule.WorkingPeriods.Count > 0;

        return new()
        {
            CompletedMinutes = TimelineIntervals.Minutes(closed, 1440),
            ActiveMinutes = TimelineIntervals.Minutes(active),
            CompletedOutsideScheduleMinutes = known
                                                  ? TimelineIntervals.Minutes(
                                                      TimelineIntervals.Except(closed, schedule.WorkingPeriods),
                                                      1440)
                                                  : null,
            ActiveOutsideScheduleMinutes = known
                                               ? TimelineIntervals.Minutes(
                                                   TimelineIntervals.Except(active, schedule.WorkingPeriods))
                                               : null,
            HasActiveSession = owned.Any(s => s.CheckOut == null),
            HasErrors = responses.Any(s => s.Issues.Count != 0)
        };
    }

    public static AttendanceTimelineSession Describe(AttendanceSession session,
                                                     IReadOnlyList<AttendanceSession> peers,
                                                     DateTime now,
                                                     DateTime deadline)
    {
        var issues = new List<AttendanceTimelineIssue>();
        if (session.CheckOut <= session.CheckIn)
            issues.Add(new(AttendanceSessionIssueCode.InvalidInterval, "Checkout must be after check-in."));
        if (peers.Any(s => s.Id != session.Id &&
                           (s.CheckOut == null || s.CheckOut > s.CheckIn) &&
                           (session.CheckOut == null || session.CheckOut > session.CheckIn) &&
                           s.CheckIn < (session.CheckOut ?? DateTime.MaxValue) &&
                           session.CheckIn < (s.CheckOut ?? DateTime.MaxValue)))
            issues.Add(new(AttendanceSessionIssueCode.OverlappingSessions, "Session intersects another session."));
        if (session.CheckOut == null && peers.Count(s => s.CheckOut == null) > 1)
            issues.Add(new(AttendanceSessionIssueCode.MultipleOpenSessions, "More than one session is open."));
        if (session.CheckOut == null && now > deadline)
            issues.Add(new(AttendanceSessionIssueCode.MissingCheckout, "The allowed checkout deadline has passed."));
        var closed = peers.Where(s => s.CheckOut > s.CheckIn)
                          .Select(s => new AttendanceWorkingInterval(s.CheckIn, s.CheckOut!.Value));

        return new()
        {
            Id = session.Id, WorkDate = session.Date, Timezone = session.Timezone,
            CheckIn = session.CheckIn, CheckOut = session.CheckOut,
            CompletedMinutes = session.CheckOut > session.CheckIn
                                   ? TimelineIntervals.Minutes([new(session.CheckIn, session.CheckOut.Value)], 1440)
                                   : 0,
            ActiveMinutes = session.CheckOut == null && session.CheckIn < now
                                ? TimelineIntervals.Minutes(
                                    TimelineIntervals.Except([new(session.CheckIn, now)], closed))
                                : 0,
            State = issues.Count > 0
                        ? AttendanceSessionState.Error
                        : session.CheckOut == null
                            ? AttendanceSessionState.Active
                            : AttendanceSessionState.Completed,
            Issues = issues
        };
    }
}