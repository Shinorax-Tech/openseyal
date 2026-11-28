using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Wfh;

public class UpdateWfhPolicyEndpoint(AppDbContext db,
                                     ICurrentUserService currentUser)
    : Endpoint<UpdateWfhPolicyRequest, WfhPolicyResponse>
{
    public override void Configure()
    {
        Patch("policies/{id}");
        Group<WfhGroup>();
        Definition.RequirePermission(AppPermissions.AttendanceManage);
    }

    public override async Task HandleAsync(UpdateWfhPolicyRequest r, CancellationToken ct)
    {
        currentUser.EnsureScope(AppPermissions.AttendanceManage, r.BranchId);
        var p = await db.WfhPolicies
                        .AuthorizeScope(currentUser, AppPermissions.AttendanceManage)
                        .Include(p => p.Branch).FirstOrDefaultAsync(p => p.Id == r.Id, ct);

        if (p == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }
        db.RequireVersion(p, r.IfMatch);

        if (r.BranchId != p.BranchId)
        {
            if (r.BranchId.HasValue && !await db.Branches.AnyAsync(b => b.Id == r.BranchId, ct))
                throw new ApiException(404, "Branch not found.");
            if (await db.WfhPolicies.AnyAsync(x => x.Id != p.Id && x.BranchId == r.BranchId, ct))
                throw new ApiException(409, "WFH policy already exists for this branch.");
        }
        p.Period = r.Period;
        p.ResetMonth = r.ResetMonth;
        p.AllottedDays = r.AllottedDays;
        p.BranchId = r.BranchId;
        p.IsEnabled = r.IsEnabled;
        p.AllowHalfDay = r.AllowHalfDay;
        p.MinimumNoticeDays = r.MinimumNoticeDays;
        p.AllowConsecutiveDaysLimit = r.AllowConsecutiveDaysLimit;
        p.RequireManagerApproval = r.RequireManagerApproval;

        await db.SaveChangesAsync(ct);
        await Send.OkAsync(WfhPolicyResponse.From(p), ct);
    }
}

public class UpdateWfhPolicyRequest : WfhPolicyInput
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = "";
}

public class UpdateWfhPolicyValidator : Validator<UpdateWfhPolicyRequest>
{
    public UpdateWfhPolicyValidator()
    {
        RuleFor(x => x.Period).IsInEnum();
        RuleFor(x => x.ResetMonth).InclusiveBetween(1, 12);
        RuleFor(x => x.AllottedDays).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MinimumNoticeDays).GreaterThanOrEqualTo(0);
        RuleFor(x => x.AllowConsecutiveDaysLimit).GreaterThan(0).When(x => x.AllowConsecutiveDaysLimit.HasValue);
    }
}