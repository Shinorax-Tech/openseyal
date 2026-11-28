using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Identity.Roles;

public class GetRoleRequest
{
    public Guid Id { get; set; }
}

public class GetRoleEndpoint(AppDbContext dbContext) : Endpoint<GetRoleRequest, RoleResponse>
{
    public override void Configure()
    {
        Get("roles/{id}");
        Group<IdentityGroup>();
        Definition.RequirePermission(AppPermissions.RolesManage, true);
    }

    public override async Task HandleAsync(GetRoleRequest req, CancellationToken ct)
    {
        var role = await dbContext.Roles
                                  .AsNoTracking()
                                  .Where(r => r.Id == req.Id)
                                  .Select(RoleResponse.Projection)
                                  .FirstOrDefaultAsync(ct);

        if (role == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(role, ct);
    }
}