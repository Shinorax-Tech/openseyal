using Seyal.Domain.Constants;
using Seyal.Domain.Services;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services;

public class PermissionCatalogTests
{
    [Fact]
    public void Catalog_UsesUniqueCanonicalIdsAndCompleteMetadata()
    {
        AppPermissions.All.Count.ShouldBe(31);

        foreach (var permission in AppPermissions.Catalog.Values)
        {
            permission.Id.ShouldMatch("^[a-z]+(?:_[a-z]+)*\\.[a-z]+$");
            permission.DisplayName.ShouldNotBeNullOrWhiteSpace();
            permission.Description.ShouldNotBeNullOrWhiteSpace();
        }
        AppPermissions.All.ShouldContain("employees.manage");
        AppPermissions.All.ShouldNotContain("Employees_Manage");
    }

    [Fact]
    public void DefaultRoles_UseOnlyCatalogPermissionsAndKeepTheirMembership()
    {
        var roles = RoleSeederService.GetDefaultRolesForOrganization(Guid.NewGuid());
        roles.Single(r => r.Name == AppRoles.Admin).Permissions.Select(p => p.PermissionName)
             .Order().ShouldBe(AppPermissions.All.Order());
        roles.Single(r => r.Name == AppRoles.HrManager).Permissions.Select(p => p.PermissionName)
             .Order().ShouldBe(AppPermissions.HrManager.Order());
        roles.Single(r => r.Name == AppRoles.Employee).Permissions.ShouldBeEmpty();
    }
}