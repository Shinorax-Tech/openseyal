using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Branches;

public class GetBranchesRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetBranchesEndpoint(AppDbContext dbContext,
                                 ICurrentUserService currentUser) : Endpoint<GetBranchesRequest, Paging<BranchResponse>>
{
    public override void Configure()
    {
        Get("branches");
        Group<CoreHRGroup>();
        Definition.AnyPermission(
            AppPermissions.OrganizationManage,
            AppPermissions.EmployeesRead,
            AppPermissions.EmployeesManage,
            AppPermissions.AttendanceManage,
            AppPermissions.PayrollRead);
    }

    public override async Task HandleAsync(GetBranchesRequest req, CancellationToken ct)
    {
        var query = dbContext.Branches.AuthorizeAnyScope(
            currentUser,
            [
                AppPermissions.OrganizationManage, AppPermissions.EmployeesRead, AppPermissions.EmployeesManage,
                AppPermissions.AttendanceManage, AppPermissions.PayrollRead
            ]).AsNoTracking();

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var result = await query
                           .Select(BranchResponse.Projection())
                           .GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}