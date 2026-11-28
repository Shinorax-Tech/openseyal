using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Policies;

public class UpdateAttendancePolicyRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Guid? BranchId { get; set; }
    public decimal FullDayHours { get; set; }
    public decimal HalfDayHours { get; set; }
    public decimal? OvertimeHours { get; set; }
    public PunchMethod AllowedPunchMethods { get; set; }
    public bool RequireLocationVerification { get; set; }
    public bool AllowEmployeeRegularization { get; set; }
    public LocationTrackingMode TrackingMode { get; set; }
    public LocationPingInterval? PingInterval { get; set; }
    public bool AutoCheckoutOnMissingPings { get; set; }
}

public class UpdateAttendancePolicyValidator : Validator<UpdateAttendancePolicyRequest>
{
    public UpdateAttendancePolicyValidator()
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

public class UpdateAttendancePolicyEndpoint(AppDbContext dbContext,
                                            ICurrentUserService currentUser)
    : Endpoint<UpdateAttendancePolicyRequest, AttendancePolicyResponse, UpdateAttendancePolicyMapper>
{
    public override void Configure()
    {
        Patch("attendance-policies/{id}");
        Group<AttendanceGroup>();
        Definition.RequirePermission(AppPermissions.AttendanceManage);
    }

    public override async Task HandleAsync(UpdateAttendancePolicyRequest req, CancellationToken ct)
    {
        currentUser.EnsureScope(AppPermissions.AttendanceManage, req.BranchId);
        var policy = await dbContext.AttendancePolicies.AuthorizeScope(
                                        currentUser,
                                        AppPermissions.AttendanceManage)
                                    .Include(p => p.Branch)
                                    .FirstOrDefaultAsync(p => p.Id == req.Id, ct);

        if (policy == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        if (req.BranchId != policy.BranchId)
        {
            if (req.BranchId.HasValue)
            {
                var branchExists = await dbContext.Branches.AnyAsync(b => b.Id == req.BranchId, ct);

                if (!branchExists)
                    throw new ApiException(400, "Invalid branch selected.", "BranchId");

                var targetBranchHasPolicy = await dbContext.AttendancePolicies.AnyAsync(
                                                p => p.BranchId == req.BranchId && p.Id != req.Id,
                                                ct);

                if (targetBranchHasPolicy)
                {
                    AddError(r => r.BranchId, "The selected branch already has an attendance policy.");
                    ThrowIfAnyErrors(409);
                }
            }
            else
            {
                var hasDefaultPolicy = await dbContext.AttendancePolicies.AnyAsync(
                                           p => p.BranchId == null && p.Id != req.Id,
                                           ct);

                if (hasDefaultPolicy)
                {
                    AddError(r => r.BranchId, "Another default attendance policy already exists.");
                    ThrowIfAnyErrors(409);
                }
            }
        }

        dbContext.RequireVersion(policy, req.IfMatch);

        Map.UpdateEntity(req, policy);

        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(policy);
        await Send.OkAsync(response, ct);
    }
}

public sealed class
    UpdateAttendancePolicyMapper : Mapper<UpdateAttendancePolicyRequest, AttendancePolicyResponse, AttendancePolicy>
{
    public override AttendancePolicy UpdateEntity(UpdateAttendancePolicyRequest r, AttendancePolicy policy)
    {
        policy.BranchId = r.BranchId;
        policy.FullDayHours = r.FullDayHours;
        policy.HalfDayHours = r.HalfDayHours;
        policy.OvertimeHours = r.OvertimeHours;
        policy.AllowedPunchMethods = r.AllowedPunchMethods;
        policy.RequireLocationVerification = r.RequireLocationVerification;
        policy.AllowEmployeeRegularization = r.AllowEmployeeRegularization;
        policy.TrackingMode = r.TrackingMode;
        policy.LocationPingIntervalMinutes = (int?)r.PingInterval;
        policy.AutoCheckoutOnMissingPings = r.AutoCheckoutOnMissingPings;

        return policy;
    }

    public override AttendancePolicyResponse FromEntity(AttendancePolicy e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            BranchId = e.BranchId,
            BranchName = e.Branch?.Name,
            FullDayHours = e.FullDayHours,
            HalfDayHours = e.HalfDayHours,
            OvertimeHours = e.OvertimeHours,
            AllowedPunchMethods = e.AllowedPunchMethods,
            RequireLocationVerification = e.RequireLocationVerification,
            AllowEmployeeRegularization = e.AllowEmployeeRegularization,
            TrackingMode = e.TrackingMode,
            PingInterval = (LocationPingInterval?)e.LocationPingIntervalMinutes,
            AutoCheckoutOnMissingPings = e.AutoCheckoutOnMissingPings,
            ConcurrencyToken = e.xmin.ToString()
        };
}