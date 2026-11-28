using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Shifts;

public class CreateShiftRequest
{
    public string Name { get; set; } = string.Empty;
    public Guid? BranchId { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public List<ShiftWorkingPeriod> WorkingPeriods { get; set; } = [];
    public int? ExpectedMinutes { get; set; }
    public int CheckoutGraceMinutes { get; set; } = 120;
    public int MaximumOpenMinutes { get; set; } = 1440;
    public int GracePeriodMinutes { get; set; }
    public bool IsFlexibleHours { get; set; }
    public bool IsRemoteAllowed { get; set; }
}

public class CreateShiftValidator : Validator<CreateShiftRequest>
{
    public CreateShiftValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Shift name is required.")
            .MaximumLength(256).WithMessage("Shift name cannot exceed 256 characters.");

        RuleFor(x => x.WorkingPeriods).NotNull()
                                      .Must(periods => periods != null && ShiftScheduleRules.AreValid(periods))
                                      .WithMessage(
                                          "Working periods must be ordered, positive, non-overlapping and within two days.");
        RuleFor(x => x.ExpectedMinutes).InclusiveBetween(1, 1440).When(x => x.ExpectedMinutes.HasValue);
        RuleFor(x => x.CheckoutGraceMinutes).InclusiveBetween(0, 1440);
        RuleFor(x => x.MaximumOpenMinutes).InclusiveBetween(1, 2880);
        RuleFor(x => x.WorkingPeriods).Empty().When(x => x.IsFlexibleHours)
                                      .WithMessage("Flexible shifts cannot define fixed working periods.");

        RuleFor(x => x.GracePeriodMinutes)
            .GreaterThanOrEqualTo(0).WithMessage("Grace period cannot be negative.");
    }
}

public class CreateShiftEndpoint(AppDbContext dbContext,
                                 ICurrentUserService currentUser)
    : Endpoint<CreateShiftRequest, ShiftResponse>
{
    public override void Configure()
    {
        Description(b => b.ClearDefaultProduces(200).Produces<ShiftResponse>(201));
        Post("shifts");
        Group<AttendanceGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.AttendanceManage);
    }

    public override async Task HandleAsync(CreateShiftRequest req, CancellationToken ct)
    {
        currentUser.EnsureScope(AppPermissions.AttendanceManage, req.BranchId);
        var duplicateExists = await dbContext.Shifts.AuthorizeScope(
                                                 currentUser,
                                                 AppPermissions.AttendanceManage)
                                             .AnyAsync(s => EF.Functions.ILike(s.Name, req.Name), ct);

        if (duplicateExists)
        {
            AddError(r => r.Name, "A shift with this name already exists.");
            ThrowIfAnyErrors(409);
        }

        var shift = new Shift
        {
            OrganizationId = currentUser.OrganizationId!.Value,
            Name = req.Name,
            BranchId = req.BranchId,
            StartTime = req.StartTime,
            EndTime = req.EndTime,
            WorkingPeriods = req.WorkingPeriods,
            ExpectedMinutes = req.ExpectedMinutes,
            CheckoutGraceMinutes = req.CheckoutGraceMinutes,
            MaximumOpenMinutes = req.MaximumOpenMinutes,
            GracePeriodMinutes = req.GracePeriodMinutes,
            IsFlexibleHours = req.IsFlexibleHours,
            IsRemoteAllowed = req.IsRemoteAllowed
        };

        dbContext.Shifts.Add(shift);
        await dbContext.SaveChangesAsync(ct);

        var responseDto = await dbContext.Shifts.AsNoTracking()
                                         .Where(e => e.Id == shift.Id)
                                         .Select(ShiftResponse.Projection)
                                         .SingleAsync(ct);

        await Send.CreatedAtAsync<GetShiftEndpoint>(new { id = shift.Id }, responseDto, cancellation: ct);
    }
}