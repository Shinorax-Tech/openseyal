using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Departments;

public class GetDepartmentsRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetDepartmentsEndpoint(AppDbContext dbContext,
                                    IStorageService storageService,
                                    ICurrentUserService currentUser)
    : Endpoint<GetDepartmentsRequest, Paging<DepartmentResponse>>
{
    public override void Configure()
    {
        Get("departments");
        Group<CoreHRGroup>();
        Definition.AnyPermission(AppPermissions.DepartmentsManage, AppPermissions.EmployeesRead);
    }

    public override async Task HandleAsync(GetDepartmentsRequest req, CancellationToken ct)
    {
        var cdnPrefix = storageService.PublicCdnPrefix;
        var query = dbContext.Departments.AuthorizeAnyScope(
            currentUser,
            [AppPermissions.DepartmentsManage, AppPermissions.EmployeesRead]).AsNoTracking();

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var result = await query
                           .Select(DepartmentResponse.Projection(cdnPrefix))
                           .GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}