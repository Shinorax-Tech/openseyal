using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Identity.Roles;

public class DeleteRoleRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class DeleteRoleEndpoint(AppDbContext dbContext) : Endpoint<DeleteRoleRequest>
{
    public override void Configure()
    {
        Delete("roles/{id}");
        Group<IdentityGroup>();
        Definition.RequirePermission(AppPermissions.RolesManage, true);
    }

    public override async Task HandleAsync(DeleteRoleRequest req, CancellationToken ct)
    {
        var role = await dbContext.Roles.FirstOrDefaultAsync(r => r.Id == req.Id, ct);

        if (role == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion<Role>(role, req.IfMatch);

        // Protect System Roles
        var systemRoles = new List<string> { AppRoles.Admin, AppRoles.HrManager, AppRoles.Employee };

        if (systemRoles.Contains(role.Name))
            throw new ApiException(409, $"System role '{role.Name}' cannot be deleted.");

        // Prevent deletion if active users are assigned
        var assignedUsersCount = await dbContext.UserRoles.CountAsync(ur => ur.RoleId == req.Id, ct);

        if (assignedUsersCount > 0)
        {
            throw new ApiException(
                409,
                $"Cannot delete this role because {assignedUsersCount} user(s) are currently assigned to it.");
        }

        // Prevent deletion if there are pending invitations targeting this role
        var pendingInvitesCount = await dbContext.Invitations
                                                 .CountAsync(
                                                     i => i.RoleAssignments.Any(r => r.RoleId == req.Id) &&
                                                          i.Status == InvitationStatus.Pending,
                                                     ct);

        if (pendingInvitesCount > 0)
        {
            throw new ApiException(
                409,
                $"Cannot delete this role because {pendingInvitesCount} pending invitation(s) are using it. Cancel the invitations first.");
        }

        dbContext.Roles.Remove(role);

        await dbContext.SaveChangesAsync(ct);

        await Send.NoContentAsync(ct);
    }
}