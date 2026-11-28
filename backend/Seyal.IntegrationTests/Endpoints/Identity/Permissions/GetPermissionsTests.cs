using System.Net;
using FastEndpoints;
using Seyal.Domain.Constants;
using Seyal.Features.Identity.Permissions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Identity.Permissions;

public class GetPermissionsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetPermissions_WithValidRole_ReturnsAllPermissions()
    {
        var client = CreateClient();

        var (rsp, res) = await client.GETAsync<GetPermissionsEndpoint, List<SystemPermissionResponse>>();

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Count.ShouldBe(AppPermissions.Catalog.Values.Count());

        var returnedCodes = res.Select(p => p.Code).OrderBy(c => c).ToList();
        var expectedCodes = AppPermissions.All.OrderBy(c => c).ToList();

        returnedCodes.ShouldBe(expectedCodes);

        // REGRESSION CHECK
        foreach (var permission in res)
        {
            permission.Name.ShouldBe(permission.Code);
            permission.DisplayName.ShouldNotBeNullOrWhiteSpace();
            permission.Description.ShouldNotBeNullOrWhiteSpace();
            permission.DisplayName.ShouldNotContain('_');
        }
    }

    [Fact]
    public async Task GetPermissions_WithoutRoleManagePermission_ReturnsForbidden()
    {
        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); });

        var (rsp, _) = await client.GETAsync<GetPermissionsEndpoint, EmptyResponse>();

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}