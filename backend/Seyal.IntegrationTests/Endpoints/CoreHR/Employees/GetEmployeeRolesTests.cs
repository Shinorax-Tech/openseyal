using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.Employees;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Employees;

public class GetEmployeeRolesTests(SeyalAppFixture app) : RoleGrantTestBase(app)
{
    [Fact]
    public async Task GrantsWithinDelegateScope_RemainReadOnly_WhenEmployeeIsOutsideReplacementScope()
    {
        var data = await SeedGrantsAsync();
        await ExecuteDbContextAsync(async db =>
        {
            var assignment = await db.EmployeeAssignments.SingleAsync(a => a.EmployeeId == data.Employee.Id);
            assignment.BranchId = data.Grants["OtherBranch"].BranchId!.Value;
            assignment.DepartmentId = null;
            await db.SaveChangesAsync();
        });
        var client = DelegateClient(data.Department.Id, globalRead: true);
        var (rsp, profile) =
            await client.GETAsync<GetEmployeeEndpoint, GetEmployeeRequest, EmployeeResponse>(
                new() { Id = data.Employee.Id });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        foreach (var grant in profile.RoleAssignments)
        {
            grant.CanEdit.ShouldBeFalse();
            grant.CanDelete.ShouldBeFalse();
            grant.EditDenialReason.ShouldBe(RoleAssignmentDenialCode.EmployeeOutsideManagementScope);
            grant.DeleteDenialReason.ShouldBe(grant.EditDenialReason);
        }
        var (edit, _) = await client.PATCHAsync<UpdateEmployeeRolesEndpoint, UpdateEmployeeRolesRequest, EmptyResponse>(
                            new()
                            {
                                Id = data.Employee.Id,
                                IfMatch = ConcurrencyTokenHelper.ToHeader(profile.ConcurrencyToken), Assignments = []
                            });
        edit.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task GrantCapabilities_MatchDelegationAndPermissionSubset_InRolesAndProfiles(
        bool departmentPermissions)
    {
        var data = await SeedGrantsAsync();
        var client = DelegateClient(data.Department.Id, departmentPermissions);
        var (rsp, roles) =
            await client.GETAsync<GetEmployeeRolesEndpoint, GetEmployeeRolesRequest, List<RoleAssignmentResponse>>(
                new() { Id = data.Employee.Id });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        roles.Count.ShouldBe(data.Grants.Count);
        var (profileRsp, profile) =
            await client.GETAsync<GetEmployeeEndpoint, GetEmployeeRequest, EmployeeResponse>(
                new() { Id = data.Employee.Id });
        profileRsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        profile.RoleAssignments.Count.ShouldBe(roles.Count);

        foreach (var role in roles)
        {
            var expected = ExpectedDenial(role.RoleName, departmentPermissions);
            role.CanEdit.ShouldBe(expected == null, role.RoleName);
            role.CanDelete.ShouldBe(expected == null, role.RoleName);
            role.EditDenialReason.ShouldBe(expected, role.RoleName);
            role.DeleteDenialReason.ShouldBe(expected, role.RoleName);
            var profileGrant = profile.RoleAssignments.Single(r => r.Id == role.Id);
            profileGrant.CanEdit.ShouldBe(role.CanEdit);
            profileGrant.CanDelete.ShouldBe(role.CanDelete);
            profileGrant.EditDenialReason.ShouldBe(role.EditDenialReason);
            profileGrant.DeleteDenialReason.ShouldBe(role.DeleteDenialReason);
        }
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task GlobalManagerAndReadOnlyViewer_GetAuthoritativeGrantFlags(bool global)
    {
        var data = await SeedGrantsAsync();
        var client = DelegateClient(data.Department.Id, global: global, readOnly: !global);
        var (_, roles) =
            await client.GETAsync<GetEmployeeRolesEndpoint, GetEmployeeRolesRequest, List<RoleAssignmentResponse>>(
                new() { Id = data.Employee.Id });

        foreach (var role in roles)
        {
            role.CanEdit.ShouldBe(global);
            role.CanDelete.ShouldBe(global);
            role.EditDenialReason.ShouldBe(global ? null : RoleAssignmentDenialCode.RoleAssignmentsManageRequired);
            role.DeleteDenialReason.ShouldBe(role.EditDenialReason);
        }
    }

    [Fact]
    public async Task DelegatedSelfEditing_IsDisabledOnEveryGrant()
    {
        var client = DelegateClient(Guid.NewGuid());
        var (_, roles) =
            await client.GETAsync<GetEmployeeRolesEndpoint, GetEmployeeRolesRequest, List<RoleAssignmentResponse>>(
                new() { Id = DefaultEmployeeId });
        roles.ShouldNotBeEmpty();

        foreach (var role in roles)
        {
            role.CanEdit.ShouldBeFalse();
            role.CanDelete.ShouldBeFalse();
            role.EditDenialReason.ShouldBe(RoleAssignmentDenialCode.DelegatedSelfEditForbidden);
            role.DeleteDenialReason.ShouldBe(role.EditDenialReason);
        }
    }

    [Fact]
    public async Task LastGlobalAdmin_IsReadOnly_EvenForGlobalRoleManager()
    {
        var (_, roles) = await CreateClient()
                             .GETAsync<GetEmployeeRolesEndpoint, GetEmployeeRolesRequest, List<RoleAssignmentResponse>>(
                                 new() { Id = DefaultEmployeeId });
        var admin = roles.Single(r => r.RoleName == AppRoles.Admin);
        admin.CanEdit.ShouldBeFalse();
        admin.CanDelete.ShouldBeFalse();
        admin.EditDenialReason.ShouldBe(RoleAssignmentDenialCode.LastGlobalAdmin);
        admin.DeleteDenialReason.ShouldBe(admin.EditDenialReason);
    }

    private async Task<(Guid OrganizationId, Employee Target, Employee Supervisor, Employee Unrelated, Role CustomRole)>
        SetupTestEnvironmentAsync()
    {
        var organizationId = DefaultOrganizationId;
        var targetUser = new User
        {
            Id = Guid.NewGuid(), OrganizationId = organizationId, ClerkId = $"c_{Guid.NewGuid():N}",
            Email = $"target_{Guid.NewGuid():N}@test.com"
        };
        var supUser = new User
        {
            Id = Guid.NewGuid(), OrganizationId = organizationId, ClerkId = $"c_{Guid.NewGuid():N}",
            Email = $"sup_{Guid.NewGuid():N}@test.com"
        };
        var unrelatedUser = new User
        {
            Id = Guid.NewGuid(), OrganizationId = organizationId, ClerkId = $"c_{Guid.NewGuid():N}",
            Email = $"unrel_{Guid.NewGuid():N}@test.com"
        };

        var supEmp = new Employee
        {
            Id = Guid.NewGuid(), UserId = supUser.Id, OrganizationId = organizationId, Status = EmployeeStatus.Active
        };
        var targetEmp = new Employee
        {
            Id = Guid.NewGuid(), UserId = targetUser.Id, OrganizationId = organizationId,
            Status = EmployeeStatus.Active,
            Supervisors = [new() { OrganizationId = DefaultOrganizationId, SupervisorId = supEmp.Id }]
        };
        var unrelatedEmp = new Employee
        {
            Id = Guid.NewGuid(), UserId = unrelatedUser.Id, OrganizationId = organizationId,
            Status = EmployeeStatus.Active
        };

        var role = new Role { Id = Guid.NewGuid(), OrganizationId = organizationId, Name = $"Role_{Guid.NewGuid():N}" };

        await ExecuteDbContextAsync(
            async db =>
            {
                await db.Users.AddRangeAsync(targetUser, supUser, unrelatedUser);
                await db.SaveChangesAsync();

                db.Employees.Add(supEmp);
                await db.SaveChangesAsync();

                await db.Employees.AddRangeAsync(targetEmp, unrelatedEmp);

                role.Permissions.Add(new() { PermissionName = AppPermissions.LeavesRead });
                db.Roles.Add(role);

                db.UserRoles.Add(new() { UserId = targetUser.Id, RoleId = role.Id, OrganizationId = organizationId });
                await db.SaveChangesAsync();
            },
            organizationId);

        return (organizationId, targetEmp, supEmp, unrelatedEmp, role);
    }

    [Fact]
    public async Task GetEmployeeRoles_WithGlobalPermission_ReturnsRoles()
    {
        var (organizationId, targetEmp, _, _, role) = await SetupTestEnvironmentAsync();

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-OrganizationId", organizationId.ToString());
        });

        var req = new GetEmployeeRolesRequest { Id = targetEmp.Id };

        var (rsp, res) =
            await client.GETAsync<GetEmployeeRolesEndpoint, GetEmployeeRolesRequest, List<RoleAssignmentResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Count.ShouldBe(1);
        res.First().RoleId.ShouldBe(role.Id);
        res.First().RoleName.ShouldBe(role.Name);
    }

    [Fact]
    public async Task GetEmployeeRoles_SelfRequest_ReturnsRoles()
    {
        var (organizationId, targetEmp, _, _, role) = await SetupTestEnvironmentAsync();

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-UserId", targetEmp.UserId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", targetEmp.Id.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OrganizationId", organizationId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        });

        var req = new GetEmployeeRolesRequest { Id = targetEmp.Id };

        var (rsp, res) =
            await client.GETAsync<GetEmployeeRolesEndpoint, GetEmployeeRolesRequest, List<RoleAssignmentResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.First().RoleId.ShouldBe(role.Id);
    }

    [Fact]
    public async Task GetEmployeeRoles_SupervisorRequest_ReturnsNotFoundWithoutAdministrativeAuthority()
    {
        var (organizationId, targetEmp, supEmp, _, role) = await SetupTestEnvironmentAsync();

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-UserId", supEmp.UserId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", supEmp.Id.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OrganizationId", organizationId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        });

        var req = new GetEmployeeRolesRequest { Id = targetEmp.Id };

        var (rsp, res) =
            await client.GETAsync<GetEmployeeRolesEndpoint, GetEmployeeRolesRequest, List<RoleAssignmentResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetEmployeeRoles_UnrelatedUserWithoutPermission_ReturnsNotFound()
    {
        var (organizationId, targetEmp, _, unrelatedEmp, _) = await SetupTestEnvironmentAsync();

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-UserId", unrelatedEmp.UserId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", unrelatedEmp.Id.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OrganizationId", organizationId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        });

        var req = new GetEmployeeRolesRequest { Id = targetEmp.Id };

        var (rsp, _) =
            await client.GETAsync<GetEmployeeRolesEndpoint, GetEmployeeRolesRequest, List<RoleAssignmentResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}