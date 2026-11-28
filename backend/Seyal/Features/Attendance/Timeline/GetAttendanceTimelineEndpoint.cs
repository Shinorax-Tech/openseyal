using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Attendance.Timeline;

[ApiResource("AttendanceTimelineQuery", Operations = ApiOps.Read)]
public sealed class GetAttendanceTimelineRequest : GridifyQuery
{
    public GetAttendanceTimelineRequest()
    {
        Page = 1;
        PageSize = 25;
    }

    [QueryParam]
    public DateOnly From { get; set; }

    [QueryParam]
    public DateOnly To { get; set; }

    [QueryParam]
    public AttendanceTimelineDetail Detail { get; set; } = AttendanceTimelineDetail.Summary;

    [QueryParam]
    public string? DisplayTimezone { get; set; }
}

public sealed class GetAttendanceTimelineValidator : Validator<GetAttendanceTimelineRequest>
{
    public GetAttendanceTimelineValidator()
    {
        RuleFor(r => r.From).GreaterThanOrEqualTo(new DateOnly(1, 1, 3));
        RuleFor(r => r.To).NotEmpty().GreaterThanOrEqualTo(r => r.From)
                          .LessThan(new DateOnly(9999, 12, 29));
        RuleFor(r => r.Detail).IsInEnum();
        RuleFor(r => r).Must(r => r.To.DayNumber - r.From.DayNumber + 1 <=
                                  (r.Detail == AttendanceTimelineDetail.Sessions ? 31 : 366))
                       .WithMessage("Date range exceeds the detail limit (31 session days or 366 summary days).");
        RuleFor(r => r.Page).InclusiveBetween(1, int.MaxValue / 100);
        RuleFor(r => r.PageSize).InclusiveBetween(1, 100);
        RuleFor(r => r.DisplayTimezone).Must(z => z == null || IsIanaTimezone(z))
                                       .WithMessage("DisplayTimezone must be a valid IANA timezone.");
    }

    internal static bool IsIanaTimezone(string value)
        => (value == "UTC" || TimeZoneInfo.TryConvertIanaIdToWindowsId(value, out _)) &&
           TimeZoneInfo.TryFindSystemTimeZoneById(value, out _);
}

// Filters are evaluated on dated, authorized assignment rows before employee deduplication.
[ApiResource("AttendanceTimeline", Operations = ApiOps.Read)]
public sealed class TimelineEmployeeFilter
{
    [ApiField(Sortable = true)]
    public Guid EmployeeId { get; set; }

    public string? EmployeeCode { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";

    [ApiField(Sortable = false)]
    public Guid BranchId { get; set; }

    [ApiField(Sortable = false)]
    public Guid? DepartmentId { get; set; }
}

public sealed class GetAttendanceTimelineEndpoint(AppDbContext db,
                                                  ICurrentUserService user,
                                                  IStorageService storage,
                                                  TimeProvider clock)
    : Endpoint<GetAttendanceTimelineRequest, AttendanceTimelineResponse>
{
    public override void Configure()
    {
        Get("attendance/timeline");
        Group<AttendanceGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
        Summary(s => s.Summary =
                         "Dated attendance schedules and totals, paginated by employee. Branch/department filters match the same authorized assignment during the range; ordering supports employeeId, employeeCode, firstName, lastName.");
    }

    public override async Task HandleAsync(GetAttendanceTimelineRequest req, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var organizationZone = await db.Organizations.Where(c => c.Id == user.OrganizationId).Select(c => c.Timezone)
                                       .SingleAsync(ct);
        var display = req.DisplayTimezone ?? organizationZone;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(display);
        var visibleStart = TimelineScheduleResolver.ToUtc(req.From, TimeOnly.MinValue, zone);
        var visibleEnd = TimelineScheduleResolver.ToUtc(req.To.AddDays(1), TimeOnly.MinValue, zone);
        var peerStart = visibleStart?.AddDays(-2);
        var peerEnd = visibleEnd?.AddDays(2);

        if (visibleStart == null || visibleEnd == null)
            throw new ApiException(400, "Display range has an ambiguous or nonexistent local midnight.");

        var authorized = db.EmployeeAssignments.AsNoTracking()
                           .AuthorizeScope(user, AppPermissions.AttendanceRead, true, true)
                           .Where(a => a.CancelledAt == null);
        var inRange = authorized.Where(a => a.EffectiveFrom <= req.To &&
                                            (a.EffectiveTo == null || a.EffectiveTo > req.From) &&
                                            a.Employee.JoinedAt <= req.To &&
                                            (a.Employee.ExitDate == null || a.Employee.ExitDate >= req.From) &&
                                            (a.Employee.ExitDate == null || a.EffectiveFrom <= a.Employee.ExitDate) &&
                                            (a.EffectiveTo == null || a.Employee.JoinedAt < a.EffectiveTo));
        var filterMap = new GridifyMapper<TimelineEmployeeFilter>().GenerateMappings();
        var filtered = inRange.Select(a => new TimelineEmployeeFilter
        {
            EmployeeId = a.EmployeeId, EmployeeCode = a.Employee.EmployeeCode,
            FirstName = a.Employee.User.FirstName, LastName = a.Employee.User.LastName,
            BranchId = a.BranchId, DepartmentId = a.DepartmentId
        });
        Paging<EmployeeTimeline> page;

        try
        {
            filtered = filtered.ApplyFiltering(req.Filter, filterMap);
            var ids = filtered.Select(e => e.EmployeeId);
            var employees = db.Employees.AsNoTracking().Where(e => ids.Contains(e.Id)).Select(e => new EmployeeTimeline
            {
                EmployeeId = e.Id, EmployeeCode = e.EmployeeCode, FirstName = e.User.FirstName,
                LastName = e.User.LastName,
                ProfileImageUrl = e.ProfileImage == null ? null : storage.PublicCdnPrefix + e.ProfileImage.ObjectKey
            });
            var order = string.IsNullOrWhiteSpace(req.OrderBy)
                            ? "firstName,lastName,employeeId"
                            : req.OrderBy + ",employeeId";
            var map = new GridifyMapper<EmployeeTimeline>().AddMap("employeeId", e => e.EmployeeId)
                                                           .AddMap("employeeCode", e => e.EmployeeCode)
                                                           .AddMap("firstName", e => e.FirstName).AddMap(
                                                               "lastName",
                                                               e => e.LastName);
            page = await employees.GridifyAsync(
                       new GridifyQuery { Page = req.Page, PageSize = req.PageSize, OrderBy = order },
                       ct,
                       map);
        }
        catch (Exception ex) when (ex is GridifyFilteringException or
                                         GridifyOrderingException or
                                         GridifyMapperException or
                                         GridifyQueryException or
                                         FormatException)
        {
            throw new ApiException(400, ex.Message);
        }
        var data = page.Data.ToList();
        var employeeIds = data.Select(e => e.EmployeeId).ToList();

        // Only page employees are hydrated. Archived schedules retain historical meaning, organization filters stay enabled.
        var assignments = await authorized.Where(a => employeeIds.Contains(a.EmployeeId))
                                          .Include(a => a.Branch).ThenInclude(b => b.WorkWeekProfile)
                                          .Include(a => a.Employee).Include(a => a.Department)
                                          .Include(a => a.WorkWeekProfile).ToListAsync(ct);
        var shiftIds = assignments.Where(a => a.ShiftId != null).Select(a => a.ShiftId!.Value).Distinct().ToList();
        var shifts = await db.Shifts.IgnoreQueryFilters(["SoftDelete"]).AsNoTracking()
                             .Where(s => shiftIds.Contains(s.Id))
                             .ToDictionaryAsync(s => s.Id, ct);
        var holidays = await db.PublicHolidays.AsNoTracking().Where(h => h.Date >= req.From && h.Date <= req.To)
                               .ToListAsync(ct);
        var sessions = await db.AttendanceSessions.AsNoTracking()
                               .AuthorizeScope(user, AppPermissions.AttendanceRead, true, true)
                               .Where(s => employeeIds.Contains(s.EmployeeId) &&
                                           ((s.Date >= req.From && s.Date <= req.To) ||
                                            (s.CheckOut == null && s.CheckIn <= now) ||
                                            (s.CheckIn < peerEnd && (s.CheckOut == null || s.CheckOut > peerStart))))
                               .Select(s => new AttendanceSession
                               {
                                   Id = s.Id, EmployeeId = s.EmployeeId, Date = s.Date,
                                   CheckIn = s.CheckIn, CheckOut = s.CheckOut, Timezone = s.Timezone,
                                   BranchId = s.BranchId,
                                   DepartmentId = s.DepartmentId
                               }).ToListAsync(ct);

        // A legacy open session can span closed punches outside the displayed range. Those minutes
        // must still be subtracted from active time without changing closed work-date attribution.
        var earliestOpen = sessions.Where(s => s.CheckOut == null && s.CheckIn < now)
                                   .Select(s => (DateTime?)s.CheckIn).Min();

        if (earliestOpen.HasValue)
        {
            var peerSessions = await db.AttendanceSessions.AsNoTracking()
                                       .AuthorizeScope(user, AppPermissions.AttendanceRead, true, true)
                                       .Where(s => employeeIds.Contains(s.EmployeeId) &&
                                                   s.CheckOut > earliestOpen &&
                                                   s.CheckIn < now)
                                       .Select(s => new AttendanceSession
                                       {
                                           Id = s.Id, EmployeeId = s.EmployeeId, Date = s.Date,
                                           CheckIn = s.CheckIn, CheckOut = s.CheckOut, Timezone = s.Timezone,
                                           BranchId = s.BranchId,
                                           DepartmentId = s.DepartmentId
                                       }).ToListAsync(ct);
            sessions = sessions.Concat(peerSessions).DistinctBy(s => s.Id).ToList();
        }
        var timesheets = await db.TimeSheets.AsNoTracking()
                                 .AuthorizeScope(user, AppPermissions.AttendanceRead, true, true)
                                 .Where(t => employeeIds.Contains(t.EmployeeId) &&
                                             t.Date >= req.From &&
                                             t.Date <= req.To)
                                 .Select(t => new { t.EmployeeId, t.Date, t.Id, t.Status, t.HoursObserved })
                                 .ToListAsync(ct);
        var leaves = await db.RequestDayAllocations.AsNoTracking()
                             .AuthorizeScope(user, AppPermissions.AttendanceRead, true, true)
                             .Where(a => employeeIds.Contains(a.EmployeeId) &&
                                         a.Date >= req.From &&
                                         a.Date <= req.To &&
                                         a.LeaveRequest != null &&
                                         a.LeaveRequest.Status == RequestStatus.Approved)
                             .Select(a => new
                             {
                                 a.EmployeeId, a.Date, a.Days, a.LeaveRequest!.PartialStartAt,
                                 a.LeaveRequest.PartialEndAt
                             })
                             .ToListAsync(ct);
        var sessionsByEmployee = sessions.ToLookup(s => s.EmployeeId);
        var assignmentsByEmployee = assignments.ToLookup(a => a.EmployeeId);
        var timesheetsByDay = timesheets.ToLookup(t => (t.EmployeeId, t.Date));
        var leavesByDay = leaves.ToLookup(l => (l.EmployeeId, l.Date));

        foreach (var employee in data)
        {
            var history = assignmentsByEmployee[employee.EmployeeId].OrderBy(a => a.EffectiveFrom).ToList();

            // Even boundary-crossing punches require authorized coverage on their owning work date.
            var punches = sessionsByEmployee[employee.EmployeeId].Where(s => history.Any(a => Covers(a, s.Date)))
                                                                 .ToList();
            var ownedByDay = punches.ToLookup(s => s.Date);

            foreach (var a in history)
            {
                var start = new[] { req.From, a.EffectiveFrom, a.Employee.JoinedAt }.Max();
                var end = new[] { req.To, a.EffectiveTo?.AddDays(-1) ?? req.To, a.Employee.ExitDate ?? req.To }.Min();

                for (var date = start; date <= end; date = date.AddDays(1))
                {
                    var timezone = TimeZoneInfo.FindSystemTimeZoneById(
                        string.IsNullOrWhiteSpace(a.Branch.Timezone) ? organizationZone : a.Branch.Timezone);
                    shifts.TryGetValue(a.ShiftId ?? Guid.Empty, out var shift);
                    var leave = leavesByDay[(employee.EmployeeId, date)].ToList();
                    var schedule = TimelineScheduleResolver.Resolve(
                        date,
                        timezone,
                        shift,
                        a.WorkWeekProfile ?? a.Branch.WorkWeekProfile,
                        holidays.Any(h
                            => h.Date == date &&
                               (h.BranchId == null || h.BranchId == a.BranchId) &&
                               h.Type == PublicHolidayType.Mandatory),
                        leave.Sum(l => l.Days),
                        leave.FirstOrDefault()?.PartialStartAt,
                        leave.FirstOrDefault()?.PartialEndAt);
                    var owned = ownedByDay[date].OrderBy(s => s.CheckIn).ThenBy(s => s.Id).ToList();
                    var responses = owned.Select(s => TimelineSessionCalculator.Describe(
                        s,
                        punches,
                        now,
                        Deadline(s, shift, TimeZoneInfo.FindSystemTimeZoneById(s.Timezone)))).ToList();
                    var sheet = timesheetsByDay[(employee.EmployeeId, date)].SingleOrDefault();
                    var day = new AttendanceTimelineDay
                    {
                        Date = date, Timezone = timezone.Id, BranchId = a.BranchId, BranchName = a.Branch.Name,
                        DepartmentId = a.DepartmentId, DepartmentName = a.Department?.Name,
                        TimesheetId = sheet?.Id, AttendanceStatus = sheet?.Status, HoursObserved = sheet?.HoursObserved,
                        Schedule = schedule,
                        Summary = TimelineSessionCalculator.Summarize(owned, schedule, responses, now, punches),
                        Sessions = req.Detail == AttendanceTimelineDetail.Sessions ? responses : null
                    };
                    employee.Days.Add(day);
                }
            }

            if (req.Detail == AttendanceTimelineDetail.Sessions && employee.Days.Count > 0)
            {
                var boundary = punches.Where(s => (s.Date < req.From || s.Date > req.To) &&
                                                  s.CheckIn < visibleEnd &&
                                                  (s.CheckOut == null || s.CheckOut > visibleStart));

                foreach (var s in boundary)
                {
                    var a = history.Single(a => Covers(a, s.Date));
                    shifts.TryGetValue(a.ShiftId ?? Guid.Empty, out var shift);
                    employee.Days[0].Sessions!.Add(
                        TimelineSessionCalculator.Describe(
                            s,
                            punches,
                            now,
                            Deadline(s, shift, TimeZoneInfo.FindSystemTimeZoneById(s.Timezone))));
                }
            }

            foreach (var day in employee.Days)
            {
                if (day.Sessions != null)
                    day.Sessions = day.Sessions.OrderBy(s => s.CheckIn).ThenBy(s => s.Id).ToList();
            }
        }
        await Send.OkAsync(
            new()
            {
                GeneratedAt = now, DisplayTimezone = display, From = req.From, To = req.To,
                Count = page.Count, Data = data
            },
            ct);
    }

    private static bool Covers(EmployeeAssignment a, DateOnly date)
        => a.EffectiveFrom <= date &&
           (a.EffectiveTo == null || date < a.EffectiveTo) &&
           a.Employee.JoinedAt <= date &&
           (a.Employee.ExitDate == null || date <= a.Employee.ExitDate);

    private static DateTime Deadline(AttendanceSession session, Shift? shift, TimeZoneInfo timezone)
    {
        var version = shift == null ? null : ShiftScheduleRules.Resolve(shift, session.Date);

        // Resolve fixed periods even for a rest-day punch: a fixed shift still supplies the checkout deadline.
        if (version != null && !version.IsFlexibleHours)
        {
            var period = version.WorkingPeriods.LastOrDefault();
            var end = period == null
                          ? TimelineScheduleResolver.ToUtc(
                              session.Date.AddDays(version.EndTime < version.StartTime ? 1 : 0),
                              version.EndTime,
                              timezone)
                          : TimelineScheduleResolver.ToUtc(
                              session.Date.AddDays(period.EndDayOffset),
                              period.EndTime,
                              timezone);

            if (end.HasValue && (version.WorkingPeriods.Count > 0 || version.StartTime != version.EndTime))
                return end.Value.AddMinutes(version.CheckoutGraceMinutes);
        }

        return session.CheckIn.AddMinutes(version?.MaximumOpenMinutes ?? 1440);
    }
}