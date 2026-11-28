using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Domain.Services.Approvals;
using Seyal.Features.Approvals;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Attendance.Regularizations;

public class CreateRegularizationRequest
{
    public Guid? SessionId { get; set; }
    public DateOnly Date { get; set; }

    /// <summary>Branch-local time on Date.</summary>
    public required TimeOnly CheckInTime { get; set; }

    /// <summary>Branch-local checkout time; omit for an open session.</summary>
    public TimeOnly? CheckOutTime { get; set; }

    /// <summary>Checkout date, defaulting to Date. Supply explicitly for overnight sessions.</summary>
    public DateOnly? CheckOutDate { get; set; }

    public RegularizationReasonType ReasonType { get; set; }
    public string Reason { get; set; } = "";
}

public class CreateRegularizationValidator : Validator<CreateRegularizationRequest>
{
    public CreateRegularizationValidator()
    {
        RuleFor(r => r.Date).NotEmpty();
        RuleFor(r => r.SessionId).Must(id => id != Guid.Empty);
        RuleFor(r => r.CheckOutDate)
            .Must((r, date) => date == null || (r.CheckOutTime.HasValue && date >= r.Date))
            .WithMessage("CheckOutDate requires CheckOutTime and cannot precede Date.");
        RuleFor(r => r.CheckOutTime)
            .Must((r, time) => time == null ||
                               (r.CheckOutDate ?? r.Date).ToDateTime(time.Value) >
                               r.Date.ToDateTime(r.CheckInTime))
            .WithMessage("CheckOut must follow CheckIn.");
        RuleFor(r => r.ReasonType).IsInEnum();
        RuleFor(r => r.Reason).NotEmpty().MaximumLength(2000);
    }
}

public class CreateMyRegularizationEndpoint(AppDbContext db,
                                            ICurrentUserService user,
                                            IEmployeeAssignmentService assignments,
                                            ITimezoneService timezone,
                                            TimeProvider clock,
                                            ApprovalWorkflow approvalWorkflow,
                                            IStorageService storageService)
    : Endpoint<CreateRegularizationRequest, RegularizationResponse>
{
    public override void Configure()
    {
        Post("me");
        Group<RegularizationGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(CreateRegularizationRequest r, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await assignments.LockAsync(user.OrganizationId!.Value, user.EmployeeId!.Value, ct);
        var assignment = await assignments.ResolveAsync(user.OrganizationId.Value, user.EmployeeId.Value, r.Date, ct) ??
                         throw new ApiException(409, "A valid assignment is required on Date.");
        var zone = await RegularizationRules.CheckEligibilityAsync(
                       db,
                       timezone,
                       clock,
                       user.OrganizationId.Value,
                       assignment.BranchId,
                       r.Date,
                       ct);
        var checkIn = RegularizationRules.ToUtc(r.Date.ToDateTime(r.CheckInTime), zone);
        DateTime? checkOut = r.CheckOutTime.HasValue
                                 ? RegularizationRules.ToUtc(
                                     (r.CheckOutDate ?? r.Date).ToDateTime(r.CheckOutTime.Value),
                                     zone)
                                 : null;

        if (checkIn > clock.GetUtcNow().UtcDateTime || checkOut > clock.GetUtcNow().UtcDateTime)
            throw new ApiException(400, "Punch times cannot be in the future.");

        AttendanceSession? session = null;

        if (r.SessionId.HasValue)
        {
            session = await db.AttendanceSessions.SingleOrDefaultAsync(
                          s => s.Id == r.SessionId && s.EmployeeId == user.EmployeeId,
                          ct);

            if (session == null)
            {
                await Send.NotFoundAsync(ct);

                return;
            }

            if (session.Date != r.Date || session.BranchId != assignment.BranchId)
                throw new ApiException(409, "The session must belong to the requested date and branch.");
        }
        await RegularizationRules.CheckOverlapAsync(
            db,
            user.EmployeeId.Value,
            r.SessionId,
            checkIn,
            checkOut,
            null,
            true,
            ct);
        var request = new AttendanceRegularizationRequest
        {
            OrganizationId = user.OrganizationId.Value, EmployeeId = user.EmployeeId.Value,
            BranchId = assignment.BranchId,
            SessionId = r.SessionId, OriginalSessionConcurrencyToken = session?.xmin, Date = r.Date,
            EligibilityDeadlineAt =
                TimeZoneInfo.ConvertTimeToUtc(r.Date.AddDays(3).ToDateTime(TimeOnly.MinValue), zone),
            CheckIn = checkIn, CheckOut = checkOut, Timezone = zone.Id, ReasonType = r.ReasonType, Reason = r.Reason
        };
        db.AttendanceRegularizationRequests.Add(request);
        await approvalWorkflow.SubmitAsync(request, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await RegularizationWorkflow.PublishAsync(request);
        var response = await db.AttendanceRegularizationRequests.Where(x => x.Id == request.Id)
                               .Select(RegularizationMapper.Projection(storageService.PublicCdnPrefix)).SingleAsync(ct);
        await Send.ResponseAsync(await ApprovalResponseQueries.EnrichAsync(HttpContext, response), 201, ct);
    }
}