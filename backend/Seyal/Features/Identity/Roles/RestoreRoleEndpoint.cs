using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Identity.Roles;

public class RestoreRoleRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class RestoreRoleEndpoint(AppDbContext dbContext) : Endpoint<RestoreRoleRequest, RoleResponse, UpdateRoleMapper>
{
    public override void Configure()
    {
        Post("roles/{id}/restore");
        Group<IdentityGroup>();
        Definition.RequirePermission(AppPermissions.RolesManage, true);
    }

    public override async Task HandleAsync(RestoreRoleRequest req, CancellationToken ct)
    {
        var role = await dbContext.Roles
                                  .IgnoreQueryFilters(["SoftDelete"])
                                  .FirstOrDefaultAsync(r => r.Id == req.Id && r.DeletedAt != null, ct);

        if (role == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        // System roles theoretically shouldn't be deleted, but if they were,
        // we can safely restore them without a duplicate name check (there can only be one).
        var systemRoles = new List<string> { AppRoles.Admin, AppRoles.HrManager, AppRoles.Employee };

        if (!systemRoles.Contains(role.Name))
        {
            var duplicateExists = await dbContext.Roles
                                                 .AnyAsync(
                                                     r => r.OrganizationId == role.OrganizationId &&
                                                          r.Id != role.Id &&
                                                          EF.Functions.ILike(r.Name, role.Name),
                                                     ct);

            if (duplicateExists)
            {
                throw new ApiException(
                    409,
                    "Cannot restore because another active role with this name already exists.");
            }
        }

        dbContext.RequireVersion(role, req.IfMatch);

        role.DeletedAt = null;

        await dbContext.SaveChangesAsync(ct);

        await Send.OkAsync(Map.FromEntity(role), ct);
    }
}