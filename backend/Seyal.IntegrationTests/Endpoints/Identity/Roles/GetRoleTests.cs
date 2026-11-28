using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Features.Identity.Roles;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Identity.Roles;

public class GetRoleTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetRole_ExistingCustomRole_ReturnsOk()
    {
        // Arrange
        var roleId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var role = new Role
            {
                OrganizationId = DefaultOrganizationId,
                Name = "Software Architect"
            };
            role.Permissions.Add(new() { PermissionName = AppPermissions.OrganizationManage });
            db.Roles.Add(role);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            roleId = role.Id;
        });

        var request = new GetRoleRequest { Id = roleId };
        var client = CreateClient();

        // Act
        var (rsp, res) = await client.GETAsync<GetRoleEndpoint, GetRoleRequest, RoleResponse>(request);

        // Assert
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        rsp.Headers.ETag.ShouldNotBeNull();
        rsp.Headers.ETag.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        res.Id.ShouldBe(roleId);
        res.Name.ShouldBe("Software Architect");
        res.IsSystemRole.ShouldBeFalse();
        res.Permissions.ShouldContain(AppPermissions.OrganizationManage);
    }

    [Fact]
    public async Task GetRole_ExistingSystemRole_ReturnsOk()
    {
        // Arrange
        var adminRoleId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var adminRole =
                await db.Roles.FirstOrDefaultAsync(
                    r => r.Name == AppRoles.Admin,
                    TestContext.Current.CancellationToken);

            if (adminRole == null)
            {
                adminRole = new()
                {
                    OrganizationId = DefaultOrganizationId,
                    Name = AppRoles.Admin
                };
                db.Roles.Add(adminRole);
                await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            }

            adminRoleId = adminRole.Id;
        });

        var request = new GetRoleRequest { Id = adminRoleId };
        var client = CreateClient();

        // Act
        var (rsp, res) = await client.GETAsync<GetRoleEndpoint, GetRoleRequest, RoleResponse>(request);

        // Assert
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        rsp.Headers.ETag.ShouldNotBeNull();
        rsp.Headers.ETag.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        res.Name.ShouldBe(AppRoles.Admin);
        res.IsSystemRole.ShouldBeTrue();
    }

    [Fact]
    public async Task GetRole_NonExistentId_ReturnsNotFound()
    {
        // Arrange
        var request = new GetRoleRequest { Id = Guid.NewGuid() };
        var client = CreateClient();

        // Act
        var (rsp, _) = await client.GETAsync<GetRoleEndpoint, GetRoleRequest, EmptyResponse>(request);

        // Assert
        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}