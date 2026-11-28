using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Domain.Services.Approvals;
using Seyal.Features.Approvals;
using Seyal.Features.Common.Services;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Attendance.Wfh;

public class CreateMyWfhRequestEndpoint(AppDbContext db,
                                        ITimezoneService timezone,
                                        TimeProvider clock,
                                        ICurrentUserService user,
                                        RequestDayAllocationService requestDayAllocationService,
                                        IAttendanceTimesheetSyncService attendanceTimesheetSyncService,
                                        ApprovalWorkflow approvalWorkflow,
                                        IStorageService storageService)
    : Endpoint<CreateWfhRequest, WfhRequestResponse>
{
    public override void Configure()
    {
        Post("requests/me");
        Group<WfhGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(CreateWfhRequest r, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var (request, error) = await CreateAsync(user.OrganizationId!.Value, user.EmployeeId!.Value, r, ct);

        if (request == null)
            throw new ApiException(error?.Status ?? 409, error?.Message ?? "Request failed.");

        await tx.CommitAsync(ct);
        await WfhEvents.PublishAsync(request);
        var response = WfhRequestResponse.From(
            request,
            storageService.GetPublicUrl(request.Employee.ProfileImage?.ObjectKey));
        await WfhResponseNames.PopulateAsync(db, [response], ct);
        await Send.ResponseAsync(await ApprovalResponseQueries.EnrichAsync(HttpContext, response), 201, ct);
    }

    private async Task<(WfhRequest? Request, (string Message, int Status)? Error)> CreateAsync(Guid organizationId,
        Guid employeeId,
        CreateWfhRequest input,
        CancellationToken ct)
    {
        await db.Database.ExecuteSqlAsync(
            $"""SELECT 1 FROM "Employees" WHERE "Id" = {employeeId} AND "OrganizationId" = {organizationId} FOR UPDATE""",
            ct);

        var employee = await db.Employees
                               .Include(e => e.ProfileImage)
                               .Include(e => e.User).Include(e => e.Department).Include(e => e.WorkWeekProfile)
                               .Include(e => e.Branch).ThenInclude(b => b!.WorkWeekProfile)
                               .FirstOrDefaultAsync(e => e.Id == employeeId, ct);

        if (employee == null)
            return (null, ("Employee record not found.", 404));

        var today = await WfhRules.TodayAsync(timezone, clock, organizationId, employee.BranchId, ct);
        var dayAllocations = await requestDayAllocationService.CalculateAsync(
                                 organizationId,
                                 employeeId,
                                 input.StartDate,
                                 input.EndDate,
                                 input.IsHalfDay,
                                 null,
                                 ct);
        var effectivePolicies = new Dictionary<Guid, WfhPolicy>();
        foreach (var branchId in dayAllocations.Select(a => a.BranchId).Distinct())
            effectivePolicies.Add(branchId, (await WfhRules.PolicyAsync(db, branchId, ct))!);

        foreach (var day in dayAllocations)
        {
            if (day.Date.DayNumber - today.DayNumber < effectivePolicies[day.BranchId].MinimumNoticeDays)
                return (null, ("Minimum notice period has not been met in an effective branch.", 400));
        }
        var requiresApproval = effectivePolicies.Values.Any(p => p.RequireManagerApproval);
        var hasConsecutiveLimit = effectivePolicies.Values.Any(p => p.AllowConsecutiveDaysLimit.HasValue);
        var history = await db.EmployeeAssignments
                              .IgnoreQueryFilters(["SoftDelete"])
                              .AsNoTracking().Include(a => a.WorkWeekProfile).Include(a => a.Branch)
                              .ThenInclude(b => b.WorkWeekProfile)
                              .Where(a => a.EmployeeId == employeeId &&
                                          a.CancelledAt == null).ToListAsync(ct);

        var leaveOverlap = await db.LeaveRequests.AnyAsync(
                               r => r.EmployeeId == employeeId &&
                                    (r.Status == RequestStatus.Pending || r.Status == RequestStatus.Approved) &&
                                    r.StartDate <= input.EndDate &&
                                    r.EndDate >= input.StartDate,
                               ct);
        var wfhOverlap = await db.WfhRequests.AnyAsync(
                             r => r.EmployeeId == employeeId &&
                                  (r.Status == RequestStatus.Pending || r.Status == RequestStatus.Approved) &&
                                  r.StartDate <= input.EndDate &&
                                  r.EndDate >= input.StartDate,
                             ct);

        if (leaveOverlap || wfhOverlap)
            return (null, ("A leave or WFH request already covers this range.", 409));

        var searchStart = input.StartDate;
        var searchEnd = input.EndDate;
        var nearby = new HashSet<DateOnly>();
        var holidays = new List<PublicHoliday>();

        bool IsWorkingDate(DateOnly date)
        {
            var assignment = history.SingleOrDefault(a => a.EffectiveFrom <= date &&
                                                          (a.EffectiveTo == null || date < a.EffectiveTo));

            return assignment != null &&
                   WfhRules.IsWorkingDate(
                       date,
                       assignment.WorkWeekProfile ?? assignment.Branch.WorkWeekProfile,
                       holidays.Where(h => h.BranchId == null || h.BranchId == assignment.BranchId));
        }

        if (hasConsecutiveLimit)
        {
            var windowStartDay = input.StartDate.DayNumber;
            var windowEndDay = input.EndDate.DayNumber;
            var leftBoundaryFound = false;
            var rightBoundaryFound = false;

            while (!leftBoundaryFound || !rightBoundaryFound)
            {
                var nextStartDay = Math.Max(DateOnly.MinValue.DayNumber, windowStartDay - 35);
                var nextEndDay = Math.Min(DateOnly.MaxValue.DayNumber, windowEndDay + 35);
                var expanded = nextStartDay != windowStartDay || nextEndDay != windowEndDay;
                windowStartDay = nextStartDay;
                windowEndDay = nextEndDay;
                searchStart = DateOnly.FromDayNumber(windowStartDay);
                searchEnd = DateOnly.FromDayNumber(windowEndDay);
                var queryStart = searchStart;
                var queryEnd = searchEnd;

                var loadedHolidays = await db.PublicHolidays.AsNoTracking()
                                             .Where(h => h.Date >= queryStart &&
                                                         h.Date <= queryEnd)
                                             .ToListAsync(ct);
                holidays = loadedHolidays;

                var existingRequests = await db.WfhRequests.AsNoTracking()
                                               .Where(req
                                                   => req.EmployeeId == employeeId &&
                                                      (req.Status ==
                                                       RequestStatus.Pending ||
                                                       req.Status ==
                                                       RequestStatus
                                                           .Approved) &&
                                                      req.StartDate <= queryEnd &&
                                                      req.EndDate >= queryStart)
                                               .Select(req => new
                                                   { req.StartDate, req.EndDate })
                                               .ToListAsync(ct);
                nearby.Clear();

                foreach (var existing in existingRequests)
                {
                    var first = existing.StartDate < searchStart ? searchStart : existing.StartDate;
                    var last = existing.EndDate > searchEnd ? searchEnd : existing.EndDate;
                    for (var date = first; date <= last; date = date.AddDays(1))
                        nearby.Add(date);
                }

                leftBoundaryFound = HasUnrequestedWorkingDate(input.StartDate.DayNumber - 1, windowStartDay, -1);
                rightBoundaryFound = HasUnrequestedWorkingDate(input.EndDate.DayNumber + 1, windowEndDay, 1);

                if (!expanded)
                    break;
            }

            bool HasUnrequestedWorkingDate(int day, int boundary, int step)
            {
                while (step < 0 ? day >= boundary : day <= boundary)
                {
                    var date = DateOnly.FromDayNumber(day);

                    if (IsWorkingDate(date) && !nearby.Contains(date))
                        return true;

                    day += step;
                }

                return boundary == DateOnly.MinValue.DayNumber || boundary == DateOnly.MaxValue.DayNumber;
            }
        }
        else
        {
            holidays = await db.PublicHolidays.AsNoTracking()
                               .Where(h => h.Date >= searchStart &&
                                           h.Date <= searchEnd)
                               .ToListAsync(ct);
        }
        var dates = dayAllocations.Where(a => a.Days > 0).Select(a => a.Date).ToList();

        if (dates.Count == 0)
            return (null, ("Selected range has no chargeable working dates.", 400));

        if (hasConsecutiveLimit)
        {
            var requested = dates.ToHashSet();
            var authorized = nearby.Concat(requested).ToHashSet();
            var run = 0;
            var runIncludesRequest = false;
            var runLimit = int.MaxValue;

            for (var d = searchStart; d <= searchEnd; d = d.AddDays(1))
            {
                if (!IsWorkingDate(d))
                    continue;

                if (authorized.Contains(d))
                {
                    run++;
                    runIncludesRequest |= requested.Contains(d);
                    var assignment = history.Single(a
                        => a.EffectiveFrom <= d && (a.EffectiveTo == null || d < a.EffectiveTo));

                    if (!effectivePolicies.TryGetValue(assignment.BranchId, out var datePolicy))
                    {
                        datePolicy = await WfhRules.PolicyAsync(db, assignment.BranchId, ct);
                        if (datePolicy != null)
                            effectivePolicies.Add(assignment.BranchId, datePolicy);
                    }
                    if (datePolicy?.AllowConsecutiveDaysLimit is { } limit)
                        runLimit = Math.Min(runLimit, limit);
                }
                else
                {
                    run = 0;
                    runIncludesRequest = false;
                    runLimit = int.MaxValue;
                }

                if (runIncludesRequest && run > runLimit)
                    return (null, ("Consecutive WFH day limit exceeded.", 409));
            }
        }

        var request = new WfhRequest
        {
            OrganizationId = organizationId, EmployeeId = employeeId,
            StartDate = input.StartDate, EndDate = input.EndDate, IsHalfDay = input.IsHalfDay,
            Reason = input.Reason, TotalDays = dates.Count == 1 && input.IsHalfDay ? .5m : dates.Count,
            Status = requiresApproval ? RequestStatus.Pending : RequestStatus.Approved,
            ApprovedAt = requiresApproval ? null : clock.GetUtcNow().UtcDateTime
        };

        var requestAllocations = new Dictionary<Guid, (WfhBalance Balance, decimal Days)>();

        foreach (var date in dates)
        {
            var day = dayAllocations.Single(a => a.Date == date);
            var datePolicy = await WfhRules.PolicyAsync(db, day.BranchId, ct);
            var balance = await WfhRules.EnsureBalanceAsync(
                              db,
                              organizationId,
                              employeeId,
                              datePolicy!,
                              date,
                              today,
                              ct);
            var cost = input.IsHalfDay ? .5m : 1m;

            if (balance.AvailableDays < cost)
                return (null, ("Insufficient WFH balance in one or more periods.", 409));

            if (request.Status == RequestStatus.Approved)
                balance.UsedDays += cost;
            else
                balance.PendingDays += cost;
            if (requestAllocations.TryGetValue(balance.Id, out var allocation))
                requestAllocations[balance.Id] = (balance, allocation.Days + cost);
            else
                requestAllocations.Add(balance.Id, (balance, cost));
        }

        foreach (var allocation in requestAllocations.Values)
        {
            request.Allocations.Add(
                new()
                {
                    OrganizationId = organizationId,
                    Balance = allocation.Balance,
                    Days = allocation.Days
                });
        }
        foreach (var day in dayAllocations)
            day.WfhRequestId = request.Id;
        db.RequestDayAllocations.AddRange(dayAllocations);
        db.WfhRequests.Add(request);
        request.Employee = employee;

        if (request.Status == RequestStatus.Approved)
        {
            await WfhTimesheetSync.RecalculateAsync(
                db,
                attendanceTimesheetSyncService,
                timezone,
                clock,
                request,
                ct);
        }
        if (requiresApproval)
            await approvalWorkflow.SubmitAsync(request, ct);
        else
            await approvalWorkflow.SubmitAsync(request, ct, false);
        await db.SaveChangesAsync(ct);

        return (request, null);
    }
}

public class CreateWfhRequest
{
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool IsHalfDay { get; set; }
    public string Reason { get; set; } = "";
}

public class CreateWfhRequestValidator : Validator<CreateWfhRequest>
{
    public CreateWfhRequestValidator()
    {
        RuleFor(x => x.StartDate).LessThanOrEqualTo(x => x.EndDate);
        RuleFor(x => x.IsHalfDay).Must((r, half) => !half || r.StartDate == r.EndDate);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1024);
        RuleFor(x => x.EndDate.DayNumber - x.StartDate.DayNumber).LessThanOrEqualTo(366)
                                                                 .WithMessage(
                                                                     "WFH request range cannot exceed 367 dates.");
    }
}