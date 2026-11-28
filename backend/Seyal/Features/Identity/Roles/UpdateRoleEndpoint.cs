using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Identity.Roles;

public class UpdateRoleRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
    public bool? IsScopedAssignable { get; set; }
    public List<string> Permissions { get; set; } = [];
}

public class UpdateRoleValidator : Validator<UpdateRoleRequest>
{
    public UpdateRoleValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Role name is required.")
            .MaximumLength(256).WithMessage("Role name cannot exceed 256 characters.");

        RuleFor(x => x.Permissions)
            .Must(BeValidPermissions).WithMessage("One or more permissions provided are invalid.");
    }

    private static bool BeValidPermissions(List<string>? permissions)
    {
        if (permissions == null || permissions.Count == 0)
            return true;

        return permissions.All(p => AppPermissions.All.Contains(p));
    }
}

public class UpdateRoleEndpoint(AppDbContext dbContext,
                                IPermissionCacheService permissionCache,
                                ICurrentUserService currentUser)
    : Endpoint<UpdateRoleRequest, RoleResponse, UpdateRoleMapper>
{
    public override void Configure()
    {
        Patch("roles/{id}");
        Group<IdentityGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
        Definition.RequirePermission(AppPermissions.RolesManage, true);
    }

    public override async Task HandleAsync(UpdateRoleRequest req, CancellationToken ct)
    {
        var role = await dbContext.Roles
                                  .Include(r => r.Permissions)
                                  .FirstOrDefaultAsync(r => r.Id == req.Id, ct);

        if (role == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        // Protection for System Roles
        var systemRoles = new List<string> { AppRoles.Admin, AppRoles.HrManager, AppRoles.Employee };
        var isSystemRole = systemRoles.Contains(role.Name);

        if (isSystemRole && role.Name != req.Name)
            throw new ApiException(400, "System roles cannot be renamed.", "Name");

        if (role.Name == AppRoles.Admin)
        {
            // Compare ignoring order to see if permissions actually changed
            var currentPerms = role.Permissions.Select(p => p.PermissionName).Order().ToList();
            var incomingPerms = req.Permissions.Distinct().Order().ToList();

            if (!currentPerms.SequenceEqual(incomingPerms))
                throw new ApiException(400, "The permissions for the Admin role cannot be modified.", "Permissions");
        }

        // Check duplicate name for non-system roles
        if (!isSystemRole)
        {
            var duplicateExists = await dbContext.Roles
                                                 .AnyAsync(
                                                     r => r.Id != req.Id && EF.Functions.ILike(r.Name, req.Name),
                                                     ct);

            if (duplicateExists)
                throw new ApiException(400, "Another role with this name already exists.", "Name");
        }

        Map.UpdateEntity(req, role);

        dbContext.RequireVersion(role, req.IfMatch);

        // Update Permissions safely
        var toRemove = Map.GetPermissionsToRemove(req, role);
        var toAdd = Map.GetPermissionsToAdd(req, role);

        foreach (var permission in toRemove)
            role.Permissions.Remove(permission);

        if (toRemove.Count != 0)
            dbContext.RolePermissions.RemoveRange(toRemove);

        if (toAdd.Count != 0)
            dbContext.RolePermissions.AddRange(toAdd);

        dbContext.Entry(role).Property(r => r.UpdatedAt).IsModified = true;

        await dbContext.SaveChangesAsync(ct);

        // Cache Invalidation for all users holding this role
        var affectedUserIds = await dbContext.UserRoles
                                             .Where(ur => ur.RoleId == role.Id)
                                             .Select(ur => ur.UserId)
                                             .ToListAsync(ct);

        foreach (var userId in affectedUserIds)
            await permissionCache.InvalidateUserPermissionsAsync(currentUser.OrganizationId!.Value, userId, ct);

        var response = Map.FromEntity(role);
        await Send.OkAsync(response, ct);
    }
}

public sealed class UpdateRoleMapper : Mapper<UpdateRoleRequest, RoleResponse, Role>
{
    public override Role UpdateEntity(UpdateRoleRequest r, Role e)
    {
        e.Name = r.Name;
        if (r.IsScopedAssignable.HasValue)
            e.IsScopedAssignable = r.IsScopedAssignable.Value;

        return e;
    }

    public override RoleResponse FromEntity(Role e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            Name = e.Name,
            IsScopedAssignable = e.IsScopedAssignable,
            IsSystemRole = e.Name is AppRoles.Admin or AppRoles.HrManager or AppRoles.Employee,
            Permissions = e.Permissions
                           .Select(p => p.PermissionName)
                           .ToList(),
            ConcurrencyToken = e.xmin.ToString()
        };

    public List<RolePermission> GetPermissionsToAdd(UpdateRoleRequest r, Role e)
    {
        var incomingPermsList = r.Permissions.Select(p => p).Distinct().ToList();
        var currentPermsList = e.Permissions.Select(p => p.PermissionName).ToList();
        var toAdd = incomingPermsList.Where(p => !currentPermsList.Contains(p)).ToList();

        return toAdd.Select(perm => new RolePermission { RoleId = e.Id, PermissionName = perm }).ToList();
    }

    public List<RolePermission> GetPermissionsToRemove(UpdateRoleRequest r, Role e)
    {
        var incomingPermsList = r.Permissions.Select(p => p).Distinct().ToList();

        return e.Permissions.Where(p => !incomingPermsList.Contains(p.PermissionName)).ToList();
    }
}