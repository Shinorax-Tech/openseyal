using System.Text.Json;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.Attendance.Timeline;
using Seyal.Features.Common.Schema;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services;

public class AttendanceTimelineCalculationTests
{
    private static readonly DateOnly Date = new(2026, 1, 22);

    private static DateTime At(int hour, int minute = 0)
        => new(2026, 1, 22, hour, minute, 0, DateTimeKind.Utc);

    private static Shift Split()
        => new()
        {
            WorkingPeriods =
            [
                new() { StartTime = new(9, 0), EndTime = new(12, 0) },
                new() { StartTime = new(13, 0), EndTime = new(18, 0) }
            ]
        };

    private static AttendanceSession Punch(int start, int? end = null)
        => new()
            { Id = Guid.NewGuid(), Date = Date, CheckIn = At(start), CheckOut = end.HasValue ? At(end.Value) : null };

    [Fact]
    public void Abigail_CompletedAndActive_AreSeparate()
    {
        var schedule = TimelineScheduleResolver.Resolve(Date, TimeZoneInfo.Utc, Split(), null, false, 0, null, null);
        schedule.ExpectedMinutes.ShouldBe(480);
        schedule.WorkingPeriods.Count.ShouldBe(2);
        var sessions = new[] { Punch(9, 12), Punch(13) };
        var responses = sessions.Select(s => TimelineSessionCalculator.Describe(s, sessions, At(14, 15), At(20)))
                                .ToList();
        var result = TimelineSessionCalculator.Summarize(sessions, schedule, responses, At(14, 15));
        result.CompletedMinutes.ShouldBe(180);
        result.ActiveMinutes.ShouldBe(75);
        result.CompletedOutsideScheduleMinutes.ShouldBe(0);
        result.ActiveOutsideScheduleMinutes.ShouldBe(0);
        responses[1].State.ShouldBe(AttendanceSessionState.Active);
    }

    [Fact]
    public void Overlaps_AreUnioned_AndActiveExcludesClosedTime()
    {
        var sessions = new[] { Punch(8, 11), Punch(10, 12), Punch(11), Punch(13) };
        var responses = sessions.Select(s => TimelineSessionCalculator.Describe(s, sessions, At(14), At(20))).ToList();
        var schedule = TimelineScheduleResolver.Resolve(Date, TimeZoneInfo.Utc, Split(), null, false, 0, null, null);
        var result = TimelineSessionCalculator.Summarize(sessions, schedule, responses, At(14));
        result.CompletedMinutes.ShouldBe(240);
        result.ActiveMinutes.ShouldBe(120);
        result.CompletedOutsideScheduleMinutes.ShouldBe(60);
        result.ActiveOutsideScheduleMinutes.ShouldBe(60);
        result.HasErrors.ShouldBeTrue();
        responses[2].Issues.Select(i => i.Code).ShouldContain(AttendanceSessionIssueCode.MultipleOpenSessions);
        responses[0].Issues.Select(i => i.Code).ShouldContain(AttendanceSessionIssueCode.OverlappingSessions);
    }

    [Fact]
    public void InvalidAndOverdueSessions_HaveSemanticIssues()
    {
        var invalid = Punch(12, 11);
        var open = Punch(9);
        AttendanceSession[] sessions = [invalid, open];
        var invalidResponse = TimelineSessionCalculator.Describe(invalid, sessions, At(21), At(20));
        invalidResponse.CompletedMinutes.ShouldBe(0);
        invalidResponse.State.ShouldBe(AttendanceSessionState.Error);
        invalidResponse.Issues.Select(i => i.Code).ShouldContain(AttendanceSessionIssueCode.InvalidInterval);
        TimelineSessionCalculator.Describe(open, sessions, At(21), At(20)).Issues.Select(i => i.Code)
                                 .ShouldContain(AttendanceSessionIssueCode.MissingCheckout);
    }

    [Fact]
    public void OvernightPeriods_UseDayOffsets_AndDoNotSplitTotals()
    {
        var shift = new Shift
            { WorkingPeriods = [new() { StartTime = new(22, 0), EndTime = new(6, 0), EndDayOffset = 1 }] };
        var schedule = TimelineScheduleResolver.Resolve(Date, TimeZoneInfo.Utc, shift, null, false, 0, null, null);
        schedule.ExpectedMinutes.ShouldBe(480);
        schedule.WorkingPeriods.Single().EndAt.ShouldBe(At(6).AddDays(1));
        var punch = Punch(22);
        punch.CheckOut = At(6).AddDays(1);
        var response = TimelineSessionCalculator.Describe(punch, [punch], At(8).AddDays(1), At(8).AddDays(1));
        response.WorkDate.ShouldBe(Date);
        response.CompletedMinutes.ShouldBe(480);
    }

    [Fact]
    public void FlexibleAndUnconfigured_HaveUnknownOutsideMinutes()
    {
        var flexible = TimelineScheduleResolver.Resolve(
            Date,
            TimeZoneInfo.Utc,
            new() { IsFlexibleHours = true },
            null,
            false,
            0,
            null,
            null);
        flexible.ExpectedMinutes.ShouldBeNull();
        flexible.WorkingPeriods.ShouldBeEmpty();
        TimelineSessionCalculator.Summarize([Punch(9, 12)], flexible, [], At(14))
                                 .CompletedOutsideScheduleMinutes.ShouldBeNull();
        TimelineScheduleResolver.Resolve(Date, TimeZoneInfo.Utc, null, null, false, 0, null, null)
                                .Kind.ShouldBe(AttendanceScheduleKind.Unconfigured);
    }

    [Fact]
    public void LeaveRestDaysAndHolidays_AdjustExpectedMinutes()
    {
        var timed = TimelineScheduleResolver.Resolve(Date, TimeZoneInfo.Utc, Split(), null, false, .5m, At(13), At(17));
        timed.Kind.ShouldBe(AttendanceScheduleKind.Leave);
        timed.ExpectedMinutes.ShouldBe(240);
        timed.WorkingPeriods.Last().StartAt.ShouldBe(At(17));
        var legacy = TimelineScheduleResolver.Resolve(Date, TimeZoneInfo.Utc, Split(), null, false, .5m, null, null);
        legacy.ExpectedMinutes.ShouldBe(240);
        legacy.WorkingPeriods.ShouldBeEmpty();
        TimelineSessionCalculator.Summarize([], legacy, [], At(14)).CompletedOutsideScheduleMinutes.ShouldBeNull();
        TimelineScheduleResolver.Resolve(Date, TimeZoneInfo.Utc, Split(), null, true, 0, null, null).ExpectedMinutes
                                .ShouldBe(0);
        TimelineScheduleResolver.Resolve(new(2026, 1, 25), TimeZoneInfo.Utc, Split(), null, false, 0, null, null)
                                .Kind.ShouldBe(AttendanceScheduleKind.RestDay);
    }

    [Theory, InlineData(2026, 3, 8, 2), InlineData(2026, 11, 1, 1)]
    public void AmbiguousOrNonexistentScheduleBoundaries_AreUnknown(int year, int month, int day, int hour)
    {
        var shift = new Shift { StartTime = new(hour, 30), EndTime = new(4, 0) };
        var date = new DateOnly(year, month, day);
        var profile = new WorkWeekProfile { Sunday = [1, 2, 3, 4, 5] };
        var schedule = TimelineScheduleResolver.Resolve(
            date,
            TimeZoneInfo.FindSystemTimeZoneById("America/New_York"),
            shift,
            profile,
            false,
            0,
            null,
            null);
        schedule.Kind.ShouldBe(AttendanceScheduleKind.Unconfigured);
        schedule.ExpectedMinutes.ShouldBeNull();
    }

    [Fact]
    public void ActiveMinutes_ExcludeClosedIntervalsAttributedToAnotherWorkDate()
    {
        var open = Punch(9);
        var closed = Punch(10, 12);
        closed.Date = Date.AddDays(-1);
        AttendanceSession[] peers = [open, closed];
        var schedule = TimelineScheduleResolver.Resolve(Date, TimeZoneInfo.Utc, Split(), null, false, 0, null, null);
        var response = TimelineSessionCalculator.Describe(open, peers, At(14), At(20));
        var summary = TimelineSessionCalculator.Summarize([open], schedule, [response], At(14), peers);
        summary.CompletedMinutes.ShouldBe(0);
        summary.ActiveMinutes.ShouldBe(180);
        response.ActiveMinutes.ShouldBe(180);
        summary.HasErrors.ShouldBeTrue();
    }

    [Fact]
    public void WorkingPeriodRules_RejectInvalidOffsetsOrderingAndZeroDuration()
    {
        ShiftScheduleRules.AreValid([new() { StartTime = new(9, 0), EndTime = new(9, 0) }])
                          .ShouldBeFalse();
        ShiftScheduleRules.AreValid([new() { StartDayOffset = -1, EndTime = new(9, 0) }])
                          .ShouldBeFalse();
        ShiftScheduleRules.AreValid(
        [
            new() { StartTime = new(13, 0), EndTime = new(18, 0) },
            new() { StartTime = new(9, 0), EndTime = new(12, 0) }
        ]).ShouldBeFalse();
        ShiftScheduleRules.AreValid(
        [
            new() { StartTime = new(9, 0), EndTime = new(12, 0) },
            new() { StartTime = new(12, 0), EndTime = new(18, 0) }
        ]).ShouldBeTrue();
    }

    [Fact]
    public void SchemaRegistry_PublishesTimelineEnumsAndDatedAssignmentFilters()
    {
        var schemas = SchemaRegistry.AllSchemas;
        var session = JsonSerializer.Serialize(schemas["AttendanceTimelineSessions"]);
        session.ShouldContain("Completed");
        session.ShouldContain("Active");
        session.ShouldContain("Error");
        JsonSerializer.Serialize(schemas["AttendanceTimelineIssues"]).ShouldContain("MissingCheckout");
        JsonSerializer.Serialize(schemas["AttendanceTimelineQuery"]).ShouldContain("Sessions");
        var employee = JsonSerializer.Serialize(schemas["AttendanceTimeline"]);
        employee.ShouldContain("branchId");
        employee.ShouldContain("departmentId");
    }
}