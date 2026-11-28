using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Identity.Roles;

public class GetAssignableRolesRequest : GridifyQuery
{
    [QueryParam]
    public Guid BranchId { get; set; }

    public Guid? DepartmentId { get; set; }
    public bool DirectReportsOnly { get; set; }
}

public class GetAssignableRolesEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<GetAssignableRolesRequest, Paging<RoleResponse>>
{
    public override void Configure()
    {
        Get("roles/assignable");
        Group<IdentityGroup>();
        Definition.AnyPermission(AppPermissions.RolesManage, AppPermissions.RoleAssignmentsManage);
    }

    public override async Task HandleAsync(GetAssignableRolesRequest req, CancellationToken ct)
    {
        var global = user.GetScope(AppPermissions.RolesManage).IsGlobal;

        if (!global &&
            (req.DirectReportsOnly ||
             !user.GetScope(AppPermissions.RoleAssignmentsManage).Allows(req.BranchId, req.DepartmentId)))
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        if (!req.DirectReportsOnly && !await db.Branches.AnyAsync(b => b.Id == req.BranchId, ct))
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        if (req.DepartmentId.HasValue &&
            !await db.Departments.AnyAsync(d => d.Id == req.DepartmentId && d.BranchId == req.BranchId, ct))
            throw new ApiException(400, "Department must belong to the selected branch.");

        var allowedPermissions = AppPermissions.All.Where(p => user.GetScope(p).Allows(req.BranchId, req.DepartmentId))
                                               .ToArray();
        var result = await db.Roles.AsNoTracking()
                             .Where(r => r.Name != AppRoles.Admin &&
                                         (global ||
                                          (r.IsScopedAssignable &&
                                           r.Permissions.All(p => allowedPermissions.Contains(p.PermissionName)))))
                             .Select(r => new RoleResponse
                             {
                                 DeletedAt = r.DeletedAt,
                                 Id = r.Id, Name = r.Name, IsScopedAssignable = r.IsScopedAssignable,
                                 IsSystemRole = r.Name == AppRoles.HrManager || r.Name == AppRoles.Employee,
                                 Permissions = r.Permissions.Select(p => p.PermissionName).ToList(),
                                 ConcurrencyToken = r.xmin.ToString()
                             }).GridifyAsync(req, ct);
        await Send.OkAsync(result, ct);
    }
}