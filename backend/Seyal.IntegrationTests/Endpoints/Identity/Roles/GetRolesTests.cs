using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities;
using Seyal.Features.Identity.Roles;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Identity.Roles;

public class GetRolesTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetRoles_PaginatedAndFiltered_ReturnsPagingOfRoleResponse()
    {
        // Arrange
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..6];

        await ExecuteDbContextAsync(async db =>
        {
            var role1 = new Role { OrganizationId = DefaultOrganizationId, Name = $"Dev-{uniqueSuffix}" };
            var role2 = new Role { OrganizationId = DefaultOrganizationId, Name = $"Ops-{uniqueSuffix}" };
            await db.Roles.AddRangeAsync(role1, role2);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        var request = new GetRolesRequest
        {
            Page = 1,
            PageSize = 10,
            Filter = $"Name =* {uniqueSuffix}"
        };

        var client = CreateClient();

        // Act
        var (rsp, res) = await client.GETAsync<GetRolesEndpoint, GetRolesRequest, Paging<RoleResponse>>(request);

        // Assert
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBeGreaterThanOrEqualTo(2);
        res.Data.Any(r => r.Name == $"Dev-{uniqueSuffix}").ShouldBeTrue();
        res.Data.Any(r => r.Name == $"Ops-{uniqueSuffix}").ShouldBeTrue();
    }

    [Fact]
    public async Task GetRoles_WithDeleted_ReturnsSoftDeletedRoles()
    {
        // Arrange
        var tempRoleName = $"TempRole-{Guid.NewGuid().ToString("N")[..6]}";

        await ExecuteDbContextAsync(async db =>
        {
            var role = new Role { OrganizationId = DefaultOrganizationId, Name = tempRoleName };
            db.Roles.Add(role);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);

            db.Roles.Remove(role);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        var request = new GetRolesRequest
        {
            IncludeDeleted = true,
            Filter = $"Name = {tempRoleName}"
        };

        var client = CreateClient();

        // Act
        var (rsp, res) = await client.GETAsync<GetRolesEndpoint, GetRolesRequest, Paging<RoleResponse>>(request);

        // Assert
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Any(r => r.Name == tempRoleName).ShouldBeTrue();
    }
}