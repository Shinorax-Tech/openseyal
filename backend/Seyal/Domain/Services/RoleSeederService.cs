using Seyal.Domain.Constants;
using Seyal.Domain.Entities;

namespace Seyal.Domain.Services;

public static class RoleSeederService
{
    public static List<Role> GetDefaultRolesForOrganization(Guid organizationId)
    {
        var adminRole = new Role
        {
            OrganizationId = organizationId,
            Name = AppRoles.Admin,
            Permissions = AppPermissions.All
                                        .Select(p => new RolePermission { PermissionName = p })
                                        .ToList()
        };

        var hrRole = new Role
        {
            OrganizationId = organizationId,
            Name = AppRoles.HrManager,
            IsScopedAssignable = true,
            Permissions = AppPermissions.HrManager
                                        .Select(p => new RolePermission { PermissionName = p })
                                        .ToList()
        };

        var employeeRole = new Role
        {
            OrganizationId = organizationId,
            Name = AppRoles.Employee,
            IsScopedAssignable = true,
            Permissions = []
        };

        return [adminRole, hrRole, employeeRole];
    }
}