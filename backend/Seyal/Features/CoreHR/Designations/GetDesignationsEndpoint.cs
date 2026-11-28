using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Designations;

public class GetDesignationsRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetDesignationsEndpoint(AppDbContext dbContext,
                                     IStorageService storageService,
                                     ICurrentUserService currentUser)
    : Endpoint<GetDesignationsRequest, Paging<DesignationResponse>>
{
    public override void Configure()
    {
        Get("designations");
        Group<CoreHRGroup>();
        Definition.AnyPermission(AppPermissions.DesignationsManage, AppPermissions.EmployeesRead);
    }

    public override async Task HandleAsync(GetDesignationsRequest req, CancellationToken ct)
    {
        var cdnPrefix = storageService.PublicCdnPrefix;
        var query = dbContext.Designations.AuthorizeAnyScope(
            currentUser,
            [AppPermissions.DesignationsManage, AppPermissions.EmployeesRead]).AsNoTracking();

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var result = await query
                           .Select(DesignationResponse.Projection(cdnPrefix))
                           .GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}