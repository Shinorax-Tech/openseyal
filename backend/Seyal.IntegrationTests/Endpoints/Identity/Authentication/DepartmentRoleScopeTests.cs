using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Identity.Authentication;

public class DepartmentRoleScopeTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task DepartmentRole_ResolvesDepartmentWithoutGrantingItsContainingBranch()
    {
        await CreateApproverClientAsync();

        await ExecuteDbContextAsync(async db =>
        {
            var department = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Engineering" };
            var role = new Role
            {
                OrganizationId = DefaultOrganizationId, Name = "Department Reviewer", IsScopedAssignable = true,
                Permissions = [new() { PermissionName = AppPermissions.LeavesRead }]
            };
            db.Departments.Add(department);
            db.Roles.Add(role);
            await db.SaveChangesAsync();
            db.UserRoles.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, UserId = DefaultApproverUserId, RoleId = role.Id,
                    BranchId = DefaultBranchId, DepartmentId = department.Id
                });
            await db.SaveChangesAsync();
            var cache = new PermissionCacheService(
                new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())),
                db);
            var scopes = await cache.GetUserScopesAsync(DefaultOrganizationId, DefaultApproverUserId);
            var scope = scopes[AppPermissions.LeavesRead];
            scope.IsGlobal.ShouldBeFalse();
            scope.AllowedBranchIds.ShouldBeEmpty();
            scope.AllowedDepartmentIds.ShouldBe([department.Id]);
            scope.Allows(DefaultBranchId, department.Id).ShouldBeTrue();
            scope.Allows(DefaultBranchId, Guid.NewGuid()).ShouldBeFalse();
        });
    }
}