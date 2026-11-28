using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Identity.Roles;

public class GetRolesRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetRolesEndpoint(AppDbContext dbContext) : Endpoint<GetRolesRequest, Paging<RoleResponse>>
{
    public override void Configure()
    {
        Get("roles");
        Group<IdentityGroup>();
        Definition.RequirePermission(AppPermissions.RolesManage, true);
    }

    public override async Task HandleAsync(GetRolesRequest req, CancellationToken ct)
    {
        var query = dbContext.Roles.AsNoTracking();

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var result = await query
                           .Select(RoleResponse.Projection)
                           .GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}