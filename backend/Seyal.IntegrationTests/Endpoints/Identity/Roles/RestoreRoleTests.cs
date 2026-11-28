using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Features.Identity.Roles;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Identity.Roles;

public class RestoreRoleTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task RestoreRole_DeletedCustomRole_Succeeds()
    {
        var roleId = Guid.Empty;
        var roleToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var name = $"DeletedRole-{Guid.NewGuid():N}";
            var role = new Role { OrganizationId = DefaultOrganizationId, Name = name };
            db.Roles.Add(role);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);

            db.Roles.Remove(role);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            roleId = role.Id;
            roleToken = role.xmin.ToString();
        });

        var request = new RestoreRoleRequest { Id = roleId };
        var client = CreateIdempotentClient(roleToken);

        var (rsp, _) = await client.POSTAsync<RestoreRoleEndpoint, RestoreRoleRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var restored = await FindEntityAsync<Role>(roleId);
        restored.ShouldNotBeNull();
        restored.DeletedAt.ShouldBeNull();
    }
}