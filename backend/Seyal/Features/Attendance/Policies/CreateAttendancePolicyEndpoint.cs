using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Policies;

public class CreateAttendancePolicyRequest
{
    public Guid? BranchId { get; set; }
    public decimal FullDayHours { get; set; }
    public decimal HalfDayHours { get; set; }
    public decimal? OvertimeHours { get; set; }
    public PunchMethod AllowedPunchMethods { get; set; }
    public bool RequireLocationVerification { get; set; }
    public bool AllowEmployeeRegularization { get; set; }
    public LocationTrackingMode TrackingMode { get; set; } = LocationTrackingMode.None;
    public LocationPingInterval? PingInterval { get; set; }
    public bool AutoCheckoutOnMissingPings { get; set; }
}

public class CreateAttendancePolicyValidator : Validator<CreateAttendancePolicyRequest>
{
    public CreateAttendancePolicyValidator()
    {
        RuleFor(x => x.FullDayHours)
            .GreaterThan(0).WithMessage("Full day hours must be greater than 0.")
            .LessThanOrEqualTo(24).WithMessage("Full day hours cannot exceed 24.");

        RuleFor(x => x.HalfDayHours)
            .GreaterThan(0).WithMessage("Half day hours must be greater than 0.")
            .LessThan(x => x.FullDayHours).WithMessage("Half day hours must be strictly less than full day hours.");

        RuleFor(x => x.OvertimeHours)
            .GreaterThanOrEqualTo(0).When(x => x.OvertimeHours.HasValue)
            .WithMessage("Overtime hours cannot be negative.");

        RuleFor(x => x.TrackingMode).IsInEnum().WithMessage("Invalid tracking mode.");

        RuleFor(x => x.PingInterval)
            .IsInEnum().When(x => x.PingInterval.HasValue).WithMessage("Invalid ping interval.")
            .NotNull().When(x => x.TrackingMode == LocationTrackingMode.Continuous)
            .WithMessage("Ping interval is required when continuous tracking is enabled.");

        RuleFor(x => x.AutoCheckoutOnMissingPings)
            .Equal(false).When(x => x.TrackingMode != LocationTrackingMode.Continuous)
            .WithMessage("Auto-checkout is only available when continuous tracking is enabled.");
    }
}

public class CreateAttendancePolicyEndpoint(AppDbContext dbContext,
                                            ICurrentUserService currentUser)
    : Endpoint<CreateAttendancePolicyRequest, AttendancePolicyResponse>
{
    public override void Configure()
    {
        Description(b => b.ClearDefaultProduces(200).Produces<AttendancePolicyResponse>(201));
        Post("attendance-policies");
        Group<AttendanceGroup>();
        Definition.RequirePermission(AppPermissions.AttendanceManage);
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(CreateAttendancePolicyRequest req, CancellationToken ct)
    {
        currentUser.EnsureScope(AppPermissions.AttendanceManage, req.BranchId);

        if (req.BranchId.HasValue)
        {
            var branchExists = await dbContext.Branches.AnyAsync(b => b.Id == req.BranchId, ct);

            if (!branchExists)
                throw new ApiException(400, "Invalid branch selected.", "BranchId");

            var branchHasPolicy = await dbContext.AttendancePolicies.AuthorizeScope(
                                      currentUser,
                                      AppPermissions.AttendanceManage).AnyAsync(p => p.BranchId == req.BranchId, ct);

            if (branchHasPolicy)
                throw new ApiException(400, "This branch already has an attendance policy.", "BranchId");
        }
        else
        {
            var hasDefaultPolicy = await dbContext.AttendancePolicies.AnyAsync(p => p.BranchId == null, ct);

            if (hasDefaultPolicy)
                throw new ApiException(409, "A default attendance policy already exists.", "BranchId");
        }

        var policy = new AttendancePolicy
        {
            OrganizationId = currentUser.OrganizationId!.Value,
            BranchId = req.BranchId,
            FullDayHours = req.FullDayHours,
            HalfDayHours = req.HalfDayHours,
            OvertimeHours = req.OvertimeHours,
            AllowedPunchMethods = req.AllowedPunchMethods,
            RequireLocationVerification = req.RequireLocationVerification,
            AllowEmployeeRegularization = req.AllowEmployeeRegularization,
            TrackingMode = req.TrackingMode,
            LocationPingIntervalMinutes = (int?)req.PingInterval,
            AutoCheckoutOnMissingPings = req.AutoCheckoutOnMissingPings
        };

        dbContext.AttendancePolicies.Add(policy);
        await dbContext.SaveChangesAsync(ct);

        var responseDto = await dbContext.AttendancePolicies.AsNoTracking()
                                         .Where(e => e.Id == policy.Id)
                                         .Select(AttendancePolicyResponse.Projection)
                                         .SingleAsync(ct);

        await Send.CreatedAtAsync<GetAttendancePolicyEndpoint>(new { id = policy.Id }, responseDto, cancellation: ct);
    }
}