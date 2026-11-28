using System.Net;
using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Constants;
using Seyal.Features.Identity.Roles;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Identity.Roles;

public class CreateRoleTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task CreateRole_WithValidData_Succeeds()
    {
        var request = new CreateRoleRequest
        {
            Name = "QA Engineer",
            Permissions = [AppPermissions.EmployeesRead, AppPermissions.LeavesRead, AppPermissions.EmployeesRead]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) = await client.POSTAsync<CreateRoleEndpoint, CreateRoleRequest, RoleResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag!.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        rsp.Headers.Location.ShouldNotBeNull();
        var (detailHttp, detail) =
            await client.GETAsync<GetRoleEndpoint, GetRoleRequest, RoleResponse>(new() { Id = res.Id });
        detailHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonSerializer.Serialize(res).ShouldBe(JsonSerializer.Serialize(detail));

        res.Name.ShouldBe(request.Name);
        res.Permissions.ShouldBe(request.Permissions.Distinct().ToArray(), true);
        res.IsSystemRole.ShouldBeFalse();

        var role = await ExecuteDbContextAsync(async db =>
                       await db.Roles.Include(r => r.Permissions)
                               .FirstOrDefaultAsync(r => r.Id == res.Id, TestContext.Current.CancellationToken));

        role.ShouldNotBeNull();
        role.Name.ShouldBe("QA Engineer");
        role.Permissions.Count.ShouldBe(2);
        role.Permissions.Select(p => p.PermissionName).ShouldContain(AppPermissions.EmployeesRead);
    }

    [Fact]
    public async Task CreateRole_DuplicateName_ReturnsBadRequest()
    {
        var existingName = "ClashingRole";

        await ExecuteDbContextAsync(async db =>
        {
            var exists = await db.Roles.AnyAsync(r => r.Name == existingName, TestContext.Current.CancellationToken);

            if (!exists)
            {
                db.Roles.Add(new() { OrganizationId = DefaultOrganizationId, Name = existingName });
                await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            }
        });

        var request = new CreateRoleRequest
        {
            Name = existingName,
            Permissions = [AppPermissions.EmployeesRead]
        };

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.POSTAsync<CreateRoleEndpoint, CreateRoleRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("A role with this name already exists");
    }

    [Fact]
    public async Task CreateRole_InvalidPermissions_ReturnsBadRequest()
    {
        var request = new CreateRoleRequest
        {
            Name = "Tester",
            Permissions = ["invalid:permission:value"]
        };

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.POSTAsync<CreateRoleEndpoint, CreateRoleRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory, InlineData("Employees_Manage"), InlineData("EmployeesManage"), InlineData("EMPLOYEES.MANAGE")]
    public async Task CreateRole_LegacyOrNonCanonicalPermission_ReturnsBadRequest(string permission)
    {
        var request = new CreateRoleRequest { Name = "Invalid legacy role", Permissions = [permission] };
        var (response, _) = await CreateIdempotentClient()
                                .POSTAsync<CreateRoleEndpoint, CreateRoleRequest, EmptyResponse>(request);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}