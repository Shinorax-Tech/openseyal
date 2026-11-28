using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Domain.Services.Approvals;
using Seyal.Features.Approvals;
using Seyal.Features.Attendance.Timeline;
using Seyal.Features.Common.Services;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.Requests;

public class CreateMyRequest
{
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public LeaveType Type { get; set; }
    public string Reason { get; set; } = string.Empty;
    public bool IsHalfDay { get; set; }
    public DateTime? PartialStartAt { get; set; }
    public DateTime? PartialEndAt { get; set; }
    public Guid? ProofId { get; set; }
}

public class CreateMyRequestValidator : Validator<CreateMyRequest>
{
    public CreateMyRequestValidator()
    {
        RuleFor(x => x.StartDate)
            .LessThanOrEqualTo(x => x.EndDate).WithMessage("Start date must be before or equal to end date.");

        RuleFor(x => x.IsHalfDay)
            .Must((req, isHalf) => !isHalf || req.StartDate == req.EndDate)
            .WithMessage("Half-day leaves can only be requested for a single date.");

        RuleFor(x => x).Must(x =>
                           (!x.PartialStartAt.HasValue && !x.PartialEndAt.HasValue) ||
                           (x.IsHalfDay &&
                            x.PartialStartAt.HasValue &&
                            x.PartialEndAt.HasValue &&
                            x.PartialStartAt.Value.Kind == DateTimeKind.Utc &&
                            x.PartialEndAt.Value.Kind == DateTimeKind.Utc &&
                            x.PartialEndAt > x.PartialStartAt &&
                            x.PartialEndAt - x.PartialStartAt <= TimeSpan.FromDays(1)))
                       .WithMessage("Timed half-day leave requires positive UTC start/end boundaries within 24 hours.");

        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("A reason is required.")
            .MaximumLength(1024).WithMessage("Reason cannot exceed 1024 characters.");

        RuleFor(x => x.Type).IsInEnum().WithMessage("Invalid leave type.");
    }
}

public sealed class CreateMyRequestMapper : Mapper<CreateMyRequest, MyLeaveRequestResponse, LeaveRequest>
{
    public LeaveRequest ToEntity(CreateMyRequest r, Guid organizationId, Guid employeeId)
        => new()
        {
            OrganizationId = organizationId,
            EmployeeId = employeeId,
            PartialStartAt = r.PartialStartAt,
            PartialEndAt = r.PartialEndAt,
            StartDate = r.StartDate,
            EndDate = r.EndDate,
            Reason = r.Reason,
            Type = r.Type,
            Status = RequestStatus.Pending,
            ProofId = r.ProofId
        };
}

public class CreateMyRequestEndpoint(AppDbContext dbContext,
                                     ICurrentUserService currentUser,
                                     RequestDayAllocationService requestDayAllocationService,
                                     ITimezoneService timezoneService,
                                     ApprovalWorkflow approvalWorkflow)
    : Endpoint<CreateMyRequest, MyLeaveRequestResponse, CreateMyRequestMapper>
{
    public override void Configure()
    {
        Post("requests/me");
        Group<LeaveGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(CreateMyRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;
        var employeeId = currentUser.EmployeeId!.Value;

        // Verify attachment permissions if a proof was specified
        if (req.ProofId.HasValue)
        {
            var proofFile = await dbContext.Files
                                           .FirstOrDefaultAsync(
                                               f => f.Id == req.ProofId.Value && f.OrganizationId == organizationId,
                                               ct);

            if (proofFile == null)
            {
                AddError(r => r.ProofId, "The specified proof file does not exist.");
                ThrowIfAnyErrors(404);
            }

            if (proofFile!.Purpose != FilePurpose.LeaveProof)
                AddError(r => r.ProofId, "The specified file is not marked as a leave proof.");

            if (proofFile.UploadedById != employeeId && proofFile.EmployeeId != employeeId)
                AddError(r => r.ProofId, "You do not have permission to attach this file.");

            ThrowIfAnyErrors(403);
        }

        await using var requestTransaction = await dbContext.Database.BeginTransactionAsync(ct);
        var lockedEmployee = await dbContext.Employees.FromSql(
                                                $"""SELECT *, xmin FROM "Employees" WHERE "Id" = {employeeId} AND "OrganizationId" = {organizationId} FOR UPDATE""")
                                            .FirstOrDefaultAsync(ct);

        if (lockedEmployee == null)
            throw new ApiException(404, "Employee record not found.");

        // Check for overlapping requests
        var hasOverlap = await dbContext.LeaveRequests.AuthorizeScope(currentUser, "", true)
                                        .AnyAsync(
                                            lr => lr.EmployeeId == employeeId &&
                                                  lr.Status != RequestStatus.Rejected &&
                                                  lr.Status != RequestStatus.Cancelled &&
                                                  req.StartDate <= lr.EndDate &&
                                                  req.EndDate >= lr.StartDate,
                                            ct);

        var hasWfhOverlap = await dbContext.WfhRequests.AnyAsync(
                                w => w.EmployeeId == employeeId &&
                                     (w.Status == RequestStatus.Pending || w.Status == RequestStatus.Approved) &&
                                     req.StartDate <= w.EndDate &&
                                     req.EndDate >= w.StartDate,
                                ct);

        if (hasOverlap || hasWfhOverlap)
            throw new ApiException(400, "You already have a pending or approved leave request during this period.");

        // Fetch employee to get scheduling DNA
        var employee = await dbContext.Employees.Include(e => e.WorkWeekProfile).Include(e => e.Branch)
                                      .ThenInclude(b => b!.WorkWeekProfile).AsNoTracking()
                                      .FirstOrDefaultAsync(e => e.Id == employeeId, ct);

        if (employee == null)
            throw new ApiException(404, "Employee record not found.");

        var dayAllocations = await requestDayAllocationService.CalculateAsync(
                                 organizationId,
                                 employeeId,
                                 req.StartDate,
                                 req.EndDate,
                                 req.IsHalfDay,
                                 req.Type,
                                 ct);

        if (req.PartialStartAt.HasValue)
        {
            var branchId = dayAllocations.First().BranchId;
            var timezone = await timezoneService
                               .GetEffectiveTimezoneAsync(organizationId, branchId, ct);
            var assignment = await dbContext
                                   .EmployeeAssignments
                                   .AsNoTracking()
                                   .Include(a => a.Shift).Include(a => a.WorkWeekProfile).Include(a => a.Branch)
                                   .ThenInclude(b => b.WorkWeekProfile)
                                   .SingleAsync(
                                       a => a.EmployeeId == employeeId &&
                                            a.CancelledAt == null &&
                                            a.EffectiveFrom <= req.StartDate &&
                                            (a.EffectiveTo == null ||
                                             req.StartDate < a.EffectiveTo),
                                       ct);
            var schedule = TimelineScheduleResolver.Resolve(
                req.StartDate,
                timezone,
                assignment.Shift,
                assignment.WorkWeekProfile ?? assignment.Branch.WorkWeekProfile,
                false,
                0,
                null,
                null);

            if (schedule.WorkingPeriods.Count > 0)
            {
                if (req.PartialStartAt < schedule.WorkingPeriods[0].StartAt ||
                    req.PartialEndAt > schedule.WorkingPeriods[^1].EndAt ||
                    !schedule.WorkingPeriods.Any(p => req.PartialStartAt < p.EndAt && req.PartialEndAt > p.StartAt))
                {
                    throw new ApiException(
                        400,
                        "Partial leave boundaries must cover scheduled work within the requested work date.");
                }
            }
            else if (DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(req.PartialStartAt.Value, timezone)) !=
                     req.StartDate)
                throw new ApiException(400, "Partial leave must start on the requested branch-local work date.");
        }
        var calculatedDays = dayAllocations.Sum(a => a.Days);

        if (calculatedDays == 0m)
        {
            throw new ApiException(
                400,
                "Your selected date range contains no chargeable working days. Request cancelled.");
        }

        // Check balance if it's not unpaid leave
        if (req.Type != LeaveType.Unpaid)
        {
            var balanceRecord = await dbContext.LeaveBalances
                                               .FirstOrDefaultAsync(
                                                   lb => lb.EmployeeId == employeeId && lb.LeaveType == req.Type,
                                                   ct);

            var currentBalance = balanceRecord?.Balance ?? 0m;

            var pendingDays = balanceRecord?.PendingDays ?? 0m;

            var effectiveBalance = Math.Max(0m, currentBalance - pendingDays);

            if (calculatedDays > effectiveBalance)
            {
                throw new ApiException(
                    400,
                    $"Insufficient {req.Type} leave balance considering your pending requests. Requested: {calculatedDays}, Available: {effectiveBalance}.");
            }
        }

        var leaveRequest = Map.ToEntity(req, currentUser.OrganizationId!.Value, currentUser.EmployeeId!.Value);
        leaveRequest.TotalDays = calculatedDays;

        foreach (var day in dayAllocations)
            day.LeaveRequestId = leaveRequest.Id;
        dbContext.RequestDayAllocations.AddRange(dayAllocations);
        dbContext.LeaveRequests.Add(leaveRequest);
        await approvalWorkflow.SubmitAsync(leaveRequest, ct);
        await dbContext.SaveChangesAsync(ct);
        await requestTransaction.CommitAsync(ct);

        if (leaveRequest.Status == RequestStatus.Pending)
        {
            await new LeaveRequestedEvent
            {
                OrganizationId = leaveRequest.OrganizationId,
                BranchId = leaveRequest.BranchId,
                EmployeeId = leaveRequest.EmployeeId,
                LeaveRequestId = leaveRequest.Id,
                StartDate = leaveRequest.StartDate,
                EndDate = leaveRequest.EndDate,
                TotalDays = leaveRequest.TotalDays,
                Type = leaveRequest.Type
            }.PublishAsync(Mode.WaitForNone, CancellationToken.None);
        }

        if (leaveRequest.Status == RequestStatus.Approved)
            await ApprovalWorkflow.PublishAsync(leaveRequest);
        var responseDto = await dbContext.LeaveRequests.AsNoTracking()
                                         .Where(r => r.Id == leaveRequest.Id)
                                         .Select(ApprovalResponseQueries.MyLeaveProjection())
                                         .SingleAsync(ct);

        await ApprovalResponseQueries.PopulateAsync(HttpContext, responseDto);
        await Send.CreatedAtAsync<GetMyRequestEndpoint>(new { id = leaveRequest.Id }, responseDto, cancellation: ct);
    }
}