using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

/// <summary>Reviewed OSH work-day counts for the calendar year through the preview date.</summary>
public sealed record OshEarnedLeavePreviewInput
{
    public Guid? EmployeeId { get; init; }
    public DateOnly JoinedAt { get; init; }
    public int WorkedDays { get; init; }
    public int EligibilityOnlyDays { get; init; }
    public OshWorkerCategory WorkerCategory { get; init; }
    public bool QualifyingSeparation { get; init; }
}

/// <summary>Previews statutory rules for a coverage selection with explicit HR-reviewed facts.</summary>
public sealed record PreviewStatutoryEarnedLeaveRequest
{
    public Guid? BranchId { get; init; }
    public Guid? EmployeeId { get; init; }
    public DateOnly Through { get; init; }
    public OshEarnedLeavePreviewInput? Osh { get; init; }
    public DateOnly? TamilNaduContinuousServiceStart { get; init; }
    public IReadOnlyList<TamilNaduServiceInterruption> TamilNaduInterruptions { get; init; } = [];

    internal Guid? ReviewedEmployeeId => EmployeeId ?? Osh?.EmployeeId;
}

/// <summary>Individual statutory calculations for review before any entitlement is posted.</summary>
public sealed record PreviewStatutoryEarnedLeaveResponse(EarnedLeaveCoverageResponse Coverage,
                                                         OshEarnedLeaveResult? Osh,
                                                         TamilNaduEarnedLeaveResult? TamilNadu,
                                                         IReadOnlyList<DateOnly> MissingOshFactDates,
                                                         IReadOnlyList<OshDayReviewEvidence> OshReviewEvidence);

/// <summary>Existing attendance and leave evidence for a date awaiting statutory review.</summary>
public sealed record OshDayReviewEvidence(DateOnly Date,
                                          Guid? TimesheetId,
                                          AttendanceStatus? AttendanceStatus,
                                          decimal? HoursWorked,
                                          IReadOnlyList<Guid> ApprovedEarnedLeaveRequestIds);

public sealed class PreviewStatutoryEarnedLeaveValidator : Validator<PreviewStatutoryEarnedLeaveRequest>
{
    public PreviewStatutoryEarnedLeaveValidator()
    {
        RuleFor(x => x.Through).Must(date => date.Year is >= 1900 and <= 9998);
        RuleFor(x => x.EmployeeId)
            .Must(id => id != Guid.Empty)
            .Must((request, id) => id == null || request.Osh?.EmployeeId == null || id == request.Osh.EmployeeId)
            .WithMessage("The employee must match the employee in the OSH inputs.");
        RuleFor(x => x.BranchId).NotNull().When(x => x.ReviewedEmployeeId.HasValue);
        RuleFor(x => x.TamilNaduContinuousServiceStart)
            .Must((request, start) => start == null || (start.Value.Year >= 1900 && start <= request.Through));
        RuleFor(x => x.TamilNaduInterruptions).Cascade(CascadeMode.Stop).NotNull()
                                              .Must((request, days) =>
                                                  days.Count <= 10_000 &&
                                                  days.All(day => day.Date >= request.TamilNaduContinuousServiceStart &&
                                                                  day.Date <= request.Through &&
                                                                  Enum.IsDefined(day.Kind)) &&
                                                  days.Select(day => day.Date).Distinct().Count() == days.Count)
                                              .WithMessage(
                                                  "Interruption dates must be distinct, classified, and within the reviewed service period.");
        When(
            x => x.Osh != null,
            () =>
            {
                RuleFor(x => x.Osh!.WorkerCategory).IsInEnum();
                RuleFor(x => x.Osh!.JoinedAt)
                    .Must((request, joinedAt) => request.ReviewedEmployeeId.HasValue
                                                     ? joinedAt == default
                                                     : joinedAt.Year >= 1900 && joinedAt <= request.Through);
                RuleFor(x => x.Osh!.WorkedDays).InclusiveBetween(0, 366);
                RuleFor(x => x.Osh!.EligibilityOnlyDays).InclusiveBetween(0, 366);
                RuleFor(x => x.Osh!).Must((request, facts) => request.ReviewedEmployeeId == null ||
                                                              (request.ReviewedEmployeeId != Guid.Empty &&
                                                               facts.WorkedDays == 0 &&
                                                               facts.EligibilityOnlyDays == 0))
                                    .WithMessage("Use reviewed day facts or manual counts for an OSH preview.");
            });
    }
}

public sealed class PreviewStatutoryEarnedLeaveEndpoint(AppDbContext db,
                                                        ICurrentUserService currentUser,
                                                        EarnedLeaveCoverageResolver coverageResolver,
                                                        IEmployeeAssignmentService assignments)
    : Endpoint<PreviewStatutoryEarnedLeaveRequest, PreviewStatutoryEarnedLeaveResponse>
{
    public override void Configure()
    {
        Post("earned-coverage/preview");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesManage);
    }

    public override async Task HandleAsync(PreviewStatutoryEarnedLeaveRequest req, CancellationToken ct)
    {
        currentUser.EnsureScope(AppPermissions.LeavesManage, req.BranchId);

        if (req.BranchId is { } branchId && !await db.Branches.AnyAsync(b => b.Id == branchId, ct))
            throw new ApiException(400, "Invalid branch selected.", nameof(req.BranchId));

        var organizationId = currentUser.OrganizationId!.Value;
        var employeeId = req.ReviewedEmployeeId;
        var datedAssignment = employeeId.HasValue
                                  ? await assignments.ResolveAsync(organizationId, employeeId.Value, req.Through, ct)
                                  : null;
        var employee = employeeId.HasValue
                           ? await db.Employees.AsNoTracking().Where(e => e.Id == employeeId.Value)
                                     .Select(e => new { e.Id, e.JoinedAt, e.ExitDate }).SingleOrDefaultAsync(ct)
                           : null;

        if (employeeId.HasValue)
        {
            if (datedAssignment == null ||
                datedAssignment.BranchId != req.BranchId ||
                !currentUser.CanAccess(
                    AppPermissions.LeavesManage,
                    datedAssignment.BranchId,
                    datedAssignment.DepartmentId) ||
                employee == null ||
                employee.JoinedAt > req.Through ||
                employee.ExitDate < req.Through)
                throw new ApiException(404, "No authorized employment assignment covers the preview date.");

            if (req.Through >= await assignments.TodayAsync(organizationId, ct))
                throw new ApiException(400, "Reviewed employee previews require a completed organization date.");
        }

        var coverage = datedAssignment == null
                           ? await coverageResolver.ResolveAsync(organizationId, req.BranchId, req.Through, ct)
                           : await coverageResolver.ResolveEmployeeAsync(datedAssignment, req.Through, ct);

        if (coverage == null || coverage.Regime == EarnedLeaveRegime.OrganizationOnly)
            throw new ApiException(409, "Statutory coverage is required on the preview date.");

        var appliesOsh = coverage.Regime is EarnedLeaveRegime.OshCode or EarnedLeaveRegime.Combined;
        var appliesTamilNadu = coverage.Regime is EarnedLeaveRegime.TamilNaduShops or EarnedLeaveRegime.Combined;

        if (appliesOsh != (req.Osh != null) || appliesTamilNadu != req.TamilNaduContinuousServiceStart.HasValue)
            throw new ApiException(400, "Provide reviewed inputs for each applicable statutory regime.");

        OshEarnedLeaveResult? osh = null;
        IReadOnlyList<DateOnly> missing = [];
        IReadOnlyList<OshDayReviewEvidence> evidence = [];

        if (employee != null && req.Osh is { } reviewed)
        {
            if (reviewed.QualifyingSeparation && employee.ExitDate != req.Through)
                throw new ApiException(400, "A separation preview must use the recorded exit date.");

            var yearStart = new DateOnly(req.Through.Year, 1, 1);
            var from = employee.JoinedAt > yearStart ? employee.JoinedAt : yearStart;
            var scopes = await db.EmployeeAssignments.AsNoTracking()
                                 .Where(a => a.EmployeeId == employee.Id &&
                                             a.CancelledAt == null &&
                                             a.EffectiveFrom <= req.Through &&
                                             (a.EffectiveTo == null || a.EffectiveTo > from))
                                 .Select(a => new { a.BranchId, a.DepartmentId }).Distinct().ToListAsync(ct);
            foreach (var scope in scopes)
                currentUser.EnsureScope(AppPermissions.LeavesManage, scope.BranchId, scope.DepartmentId);

            var revisions = await db.EarnedLeaveDayFacts.AsNoTracking()
                                    .Where(f => f.EmployeeId == employee.Id && f.Date >= from && f.Date <= req.Through)
                                    .GroupBy(f => f.Date)
                                    .Select(g => g.OrderByDescending(f => f.Revision).First())
                                    .ToListAsync(ct);
            foreach (var revision in revisions)
                currentUser.EnsureScope(AppPermissions.LeavesManage, revision.BranchId, revision.DepartmentId);

            var byDate = revisions.ToDictionary(f => f.Date);
            missing = Enumerable.Range(from.DayNumber, req.Through.DayNumber - from.DayNumber + 1)
                                .Select(DateOnly.FromDayNumber).Where(date => !byDate.ContainsKey(date)).ToArray();

            if (missing.Count == 0)
            {
                var worked = revisions.Count(f => f.Kind == OshEarnedLeaveDayKind.Worked);
                var eligibilityOnly = revisions.Count(f => f.Kind is OshEarnedLeaveDayKind.Layoff or
                                                                     OshEarnedLeaveDayKind.MaternityLeave or
                                                                     OshEarnedLeaveDayKind.AnnualLeave);
                osh = StatutoryEarnedLeaveCalculator.EvaluateOsh(
                    employee.JoinedAt,
                    req.Through,
                    worked,
                    eligibilityOnly,
                    coverage.OshWorkerCategory ?? reviewed.WorkerCategory,
                    reviewed.QualifyingSeparation);
            }
            else
                evidence = await ReadReviewEvidenceAsync(employee.Id, missing, ct);
        }
        else if (req.Osh is { } facts)
        {
            try
            {
                osh = StatutoryEarnedLeaveCalculator.EvaluateOsh(
                    facts.JoinedAt,
                    req.Through,
                    facts.WorkedDays,
                    facts.EligibilityOnlyDays,
                    facts.WorkerCategory,
                    facts.QualifyingSeparation);
            }
            catch (ArgumentOutOfRangeException)
            {
                throw new ApiException(
                    400,
                    "OSH day counts must fit within the observed calendar-year service period.",
                    nameof(req.Osh));
            }
        }

        var tamilNadu = req.TamilNaduContinuousServiceStart is { } start
                            ? StatutoryEarnedLeaveCalculator.EvaluateTamilNadu(
                                start,
                                req.Through,
                                req.TamilNaduInterruptions)
                            : null;

        await Send.OkAsync(new(EarnedLeaveCoverageResponse.From(coverage), osh, tamilNadu, missing, evidence), ct);
    }

    private async Task<IReadOnlyList<OshDayReviewEvidence>> ReadReviewEvidenceAsync(Guid employeeId,
        IReadOnlyList<DateOnly> dates,
        CancellationToken ct)
    {
        var sheets = await db.TimeSheets.AsNoTracking()
                             .Where(s => s.EmployeeId == employeeId && dates.Contains(s.Date))
                             .Select(s => new { s.Date, s.Id, s.Status, s.HoursWorked, s.BranchId, s.DepartmentId })
                             .ToListAsync(ct);
        var sheetByDate = sheets.Where(s => currentUser.CanAccess(
                                    AppPermissions.LeavesManage,
                                    s.BranchId,
                                    s.DepartmentId))
                                .ToDictionary(s => s.Date);
        var leave = await db.RequestDayAllocations.AsNoTracking()
                            .Where(a => a.EmployeeId == employeeId &&
                                        dates.Contains(a.Date) &&
                                        a.Days > 0 &&
                                        a.LeaveRequest != null &&
                                        a.LeaveRequest.Status == RequestStatus.Approved &&
                                        a.LeaveRequest.Type == LeaveType.Earned)
                            .Select(a => new { a.Date, a.LeaveRequestId, a.BranchId, a.DepartmentId })
                            .ToListAsync(ct);
        var leaveByDate = leave.Where(a => currentUser.CanAccess(
                                   AppPermissions.LeavesManage,
                                   a.BranchId,
                                   a.DepartmentId))
                               .ToLookup(a => a.Date, a => a.LeaveRequestId!.Value);

        return dates.Select(date =>
        {
            var sheet = sheetByDate.GetValueOrDefault(date);

            return new OshDayReviewEvidence(
                date,
                sheet?.Id,
                sheet?.Status,
                sheet?.HoursWorked,
                leaveByDate[date].Distinct().Order().ToArray());
        }).ToArray();
    }
}