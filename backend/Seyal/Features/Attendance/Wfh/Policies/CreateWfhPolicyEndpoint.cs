using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Wfh;

public class CreateWfhPolicyEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<CreateWfhPolicyRequest, WfhPolicyResponse>
{
    public override void Configure()
    {
        Post("policies");
        Group<WfhGroup>();
        Definition.RequirePermission(AppPermissions.AttendanceManage);
    }

    public override async Task HandleAsync(CreateWfhPolicyRequest r, CancellationToken ct)
    {
        user.EnsureScope(AppPermissions.AttendanceManage, r.BranchId);

        if (r.BranchId.HasValue && !await db.Branches.AnyAsync(b => b.Id == r.BranchId, ct))
            throw new ApiException(404, "Branch not found.");
        if (await db.WfhPolicies.AnyAsync(p => p.BranchId == r.BranchId, ct))
            throw new ApiException(409, "WFH policy already exists for this branch.");

        var p = new WfhPolicy
        {
            OrganizationId = user.OrganizationId!.Value, BranchId = r.BranchId,
            IsEnabled = r.IsEnabled, Period = r.Period, ResetMonth = r.ResetMonth, AllottedDays = r.AllottedDays,
            AllowHalfDay = r.AllowHalfDay, MinimumNoticeDays = r.MinimumNoticeDays,
            AllowConsecutiveDaysLimit = r.AllowConsecutiveDaysLimit,
            RequireManagerApproval = r.RequireManagerApproval
        };
        db.WfhPolicies.Add(p);
        await db.SaveChangesAsync(ct);
        await Send.ResponseAsync(WfhPolicyResponse.From(p), 201, ct);
    }
}

public class CreateWfhPolicyRequest : WfhPolicyInput { }

public class WfhPolicyValidator : Validator<CreateWfhPolicyRequest>
{
    public WfhPolicyValidator()
    {
        RuleFor(x => x.Period).IsInEnum();
        RuleFor(x => x.ResetMonth).InclusiveBetween(1, 12);
        RuleFor(x => x.AllottedDays).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MinimumNoticeDays).GreaterThanOrEqualTo(0);
        RuleFor(x => x.AllowConsecutiveDaysLimit).GreaterThan(0).When(x => x.AllowConsecutiveDaysLimit.HasValue);
    }
}