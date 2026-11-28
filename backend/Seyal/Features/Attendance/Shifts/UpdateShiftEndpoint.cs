using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Shifts;

public class UpdateShiftRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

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

public class UpdateShiftValidator : Validator<UpdateShiftRequest>
{
    public UpdateShiftValidator()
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

public class UpdateShiftEndpoint(AppDbContext dbContext,
                                 ICurrentUserService currentUser)
    : Endpoint<UpdateShiftRequest, ShiftResponse, UpdateShiftMapper>
{
    public override void Configure()
    {
        Patch("shifts/{id}");
        Group<AttendanceGroup>();
        Definition.RequirePermission(AppPermissions.AttendanceManage);
    }

    public override async Task HandleAsync(UpdateShiftRequest req, CancellationToken ct)
    {
        currentUser.EnsureScope(AppPermissions.AttendanceManage, req.BranchId);
        var shift = await dbContext.Shifts.AuthorizeScope(
                                       currentUser,
                                       AppPermissions.AttendanceManage)
                                   .Include(s => s.Assignments).Include(s => s.Branch)
                                   .FirstOrDefaultAsync(s => s.Id == req.Id, ct);

        if (shift == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var duplicateExists = await dbContext.Shifts
                                             .AnyAsync(s => s.Id != req.Id && EF.Functions.ILike(s.Name, req.Name), ct);

        if (duplicateExists)
        {
            AddError(r => r.Name, "Another shift with this name already exists.");
            ThrowIfAnyErrors(409);
        }

        dbContext.RequireVersion(shift, req.IfMatch);

        Map.UpdateEntity(req, shift);

        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(shift);
        await Send.OkAsync(response, ct);
    }
}

public sealed class UpdateShiftMapper : Mapper<UpdateShiftRequest, ShiftResponse, Shift>
{
    public override Shift UpdateEntity(UpdateShiftRequest r, Shift shift)
    {
        shift.WorkingPeriods = r.WorkingPeriods;
        shift.ExpectedMinutes = r.ExpectedMinutes;
        shift.CheckoutGraceMinutes = r.CheckoutGraceMinutes;
        shift.MaximumOpenMinutes = r.MaximumOpenMinutes;
        shift.Name = r.Name;
        shift.BranchId = r.BranchId;
        shift.StartTime = r.StartTime;
        shift.EndTime = r.EndTime;
        shift.GracePeriodMinutes = r.GracePeriodMinutes;
        shift.IsFlexibleHours = r.IsFlexibleHours;
        shift.IsRemoteAllowed = r.IsRemoteAllowed;

        return shift;
    }

    public override ShiftResponse FromEntity(Shift e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            Name = e.Name,
            BranchId = e.BranchId,
            BranchName = e.Branch?.Name,
            StartTime = e.StartTime,
            EndTime = e.EndTime,
            WorkingPeriods = e.WorkingPeriods,
            ExpectedMinutes = e.ExpectedMinutes,
            CheckoutGraceMinutes = e.CheckoutGraceMinutes,
            MaximumOpenMinutes = e.MaximumOpenMinutes,
            GracePeriodMinutes = e.GracePeriodMinutes,
            IsFlexibleHours = e.IsFlexibleHours,
            IsRemoteAllowed = e.IsRemoteAllowed,
            EmployeeCount = e.Assignments.Select(a => a.EmployeeId).Distinct().Count(),
            ConcurrencyToken = e.xmin.ToString()
        };
}