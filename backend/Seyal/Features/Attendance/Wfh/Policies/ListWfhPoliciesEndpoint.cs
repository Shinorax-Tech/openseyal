using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Wfh;

public class ListWfhPoliciesEndpoint(AppDbContext db,
                                     ICurrentUserService currentUser)
    : Endpoint<WfhPolicyListQuery, Paging<WfhPolicyResponse>>
{
    public override void Configure()
    {
        Get("policies");
        Group<WfhGroup>();
        Policies(AppPermissions.AttendanceRead);
    }

    public override async Task HandleAsync(WfhPolicyListQuery r, CancellationToken ct)
    {
        var query = db.WfhPolicies
                      .AuthorizeScope(
                          currentUser,
                          AppPermissions.AttendanceRead,
                          false,
                          false,
                          true).AsNoTracking();
        if (r.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var result = await query.Select(p => new WfhPolicyResponse
        {
            Id = p.Id, BranchId = p.BranchId, BranchName = p.Branch == null ? null : p.Branch.Name,
            IsEnabled = p.IsEnabled, Period = p.Period, ResetMonth = p.ResetMonth, AllottedDays = p.AllottedDays,
            AllowHalfDay = p.AllowHalfDay, MinimumNoticeDays = p.MinimumNoticeDays,
            AllowConsecutiveDaysLimit = p.AllowConsecutiveDaysLimit,
            RequireManagerApproval = p.RequireManagerApproval, DeletedAt = p.DeletedAt,
            ConcurrencyToken = p.xmin.ToString()
        }).GridifyAsync(r, ct);
        await Send.OkAsync(result, ct);
    }
}

public class WfhPolicyListQuery : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}