using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Features.Common;
using Seyal.Features.Identity.Roles;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Identity.Roles;

public class UpdateRoleTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(false, true), InlineData(true, false), InlineData(true, null)]
    public async Task UpdateRole_Assignability_IsPersistedOrPreserved(bool initial, bool? requested)
    {
        var roleId = Guid.Empty;
        var token = string.Empty;
        var name = $"Assignable-{Guid.NewGuid():N}";
        await ExecuteDbContextAsync(async db =>
        {
            var role = new Role { OrganizationId = DefaultOrganizationId, Name = name, IsScopedAssignable = initial };
            db.Roles.Add(role);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            roleId = role.Id;
            token = ConcurrencyTokenHelper.ToHeader(role.xmin);
        });

        var client = CreateIdempotentClient(token);
        var (rsp, response) = await client.PATCHAsync<UpdateRoleEndpoint, UpdateRoleRequest, RoleResponse>(
                                  new() { Id = roleId, Name = name, IsScopedAssignable = requested });

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.IsScopedAssignable.ShouldBe(requested ?? initial);
        await ExecuteDbContextAsync(async db =>
        {
            var persisted = await db.Roles.AsNoTracking().SingleAsync(r => r.Id == roleId);
            persisted.IsScopedAssignable.ShouldBe(requested ?? initial);
        });
    }

    [Fact]
    public async Task UpdateRole_ValidCustomRole_Succeeds()
    {
        var roleId = Guid.Empty;
        var concurrencyToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var role = new Role { OrganizationId = DefaultOrganizationId, Name = $"Custom-{Guid.NewGuid():N}" };
            db.Roles.Add(role);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);

            roleId = role.Id;
            var freshRole = await db.Roles.AsNoTracking().FirstAsync(r => r.Id == role.Id);
            concurrencyToken = ConcurrencyTokenHelper.ToHeader(freshRole.xmin);
        });

        var request = new UpdateRoleRequest
        {
            Id = roleId,
            Name = $"UpdatedName-{Guid.NewGuid():N}",
            Permissions = [AppPermissions.EmployeesRead]
        };

        var client = CreateIdempotentClient(concurrencyToken);

        // Act
        var (rsp, res) =
            await client.PATCHAsync<UpdateRoleEndpoint, UpdateRoleRequest, RoleResponse>(request);

        // Assert
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(roleId);
        res.Name.ShouldBe(request.Name);
        res.Permissions.ShouldContain(AppPermissions.EmployeesRead);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag!.Tag.Trim('"').ShouldBe(res.ConcurrencyToken);
    }

    [Fact]
    public async Task UpdateRole_SystemRoleRename_ReturnsBadRequest()
    {
        var adminRoleId = Guid.Empty;
        var concurrencyToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var adminRole =
                await db.Roles.FirstAsync(r => r.Name == AppRoles.Admin, TestContext.Current.CancellationToken);
            adminRoleId = adminRole.Id;
            concurrencyToken = ConcurrencyTokenHelper.ToHeader(adminRole.xmin);
        });

        var request = new UpdateRoleRequest
        {
            Id = adminRoleId,
            Name = "SuperAdmin",
            Permissions = AppPermissions.All.ToList()
        };

        var client = CreateIdempotentClient(concurrencyToken);

        // Act
        var (rsp, _) = await client.PATCHAsync<UpdateRoleEndpoint, UpdateRoleRequest, EmptyResponse>(request);

        // Assert
        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("System roles cannot be renamed.");
    }

    [Fact]
    public async Task UpdateRole_ModifyAdminPermissions_ReturnsBadRequest()
    {
        var adminRoleId = Guid.Empty;
        var concurrencyToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var adminRole =
                await db.Roles.FirstAsync(r => r.Name == AppRoles.Admin, TestContext.Current.CancellationToken);
            adminRoleId = adminRole.Id;
            concurrencyToken = ConcurrencyTokenHelper.ToHeader(adminRole.xmin);
        });

        var request = new UpdateRoleRequest
        {
            Id = adminRoleId,
            Name = AppRoles.Admin,
            Permissions = [AppPermissions.EmployeesRead]
        };

        var client = CreateIdempotentClient(concurrencyToken);

        // Act
        var (rsp, _) = await client.PATCHAsync<UpdateRoleEndpoint, UpdateRoleRequest, EmptyResponse>(request);

        // Assert
        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("The permissions for the Admin role cannot be modified.");
    }

    [Fact]
    public async Task UpdateRole_ConcurrencyFailure_ReturnsPreconditionFailed()
    {
        var roleId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var role = new Role
            {
                OrganizationId = DefaultOrganizationId, Name = $"ConcurrencyRole-{Guid.NewGuid().ToString("N")[..6]}"
            };
            db.Roles.Add(role);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            roleId = role.Id;
        });

        var concurrencyToken = ConcurrencyTokenHelper.ToHeader(999999);

        var request = new UpdateRoleRequest
        {
            Id = roleId,
            Name = $"NewName-{Guid.NewGuid():N}",
            Permissions = []
        };

        var client = CreateIdempotentClient(concurrencyToken);

        // Act
        var (rsp, _) = await client.PATCHAsync<UpdateRoleEndpoint, UpdateRoleRequest, EmptyResponse>(request);

        // Assert
        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }
}