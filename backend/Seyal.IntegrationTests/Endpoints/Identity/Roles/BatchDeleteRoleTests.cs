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

public class BatchDeleteRoleTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task BatchDeleteRole_ValidRoles_SoftDeletesSuccessfully()
    {
        var r1Id = Guid.Empty;
        var r2Id = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var r1 = new Role { OrganizationId = DefaultOrganizationId, Name = $"BDelRole_1_{Guid.NewGuid():N}" };
            var r2 = new Role { OrganizationId = DefaultOrganizationId, Name = $"BDelRole_2_{Guid.NewGuid():N}" };
            await db.Roles.AddRangeAsync(r1, r2);
            await db.SaveChangesAsync();
            r1Id = r1.Id;
            r2Id = r2.Id;
        });

        var request = new BatchDeleteRoleRequest
        {
            Items =
            [
                new() { Id = r1Id, IfMatch = await GetConcurrencyTokenAsync<Role>(r1Id) },
                new() { Id = r2Id, IfMatch = await GetConcurrencyTokenAsync<Role>(r2Id) }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.POSTAsync<BatchDeleteRoleEndpoint, BatchDeleteRoleRequest, BatchOperationResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(2);
        res.Successful.Count.ShouldBe(2);
        res.Failed.Count.ShouldBe(0);

        // Verify entity cannot be found on a normal filtered query
        var active1 = await FindEntityAsync<Role>(r1Id);
        active1.ShouldBeNull();
        var active2 = await FindEntityAsync<Role>(r2Id);
        active2.ShouldBeNull();

        // Verify entity can be found on an unfiltered query and has its timestamp set
        var softDeleted1 = await FindEntityAsync<Role>(r1Id, true);
        softDeleted1.ShouldNotBeNull();
        softDeleted1.DeletedAt.ShouldNotBeNull();

        var softDeleted2 = await FindEntityAsync<Role>(r2Id, true);
        softDeleted2.ShouldNotBeNull();
        softDeleted2.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task BatchDeleteRole_MixedSuccess_ReturnsPartialSuccess()
    {
        var validRoleId = Guid.Empty;
        var occupiedRoleId = Guid.Empty;
        var adminRoleId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var validRole =
                new Role { OrganizationId = DefaultOrganizationId, Name = $"BValidRole_{Guid.NewGuid():N}" };
            var occupiedRole = new Role
                { OrganizationId = DefaultOrganizationId, Name = $"BOccupiedRole_{Guid.NewGuid():N}" };
            await db.Roles.AddRangeAsync(validRole, occupiedRole);
            await db.SaveChangesAsync();

            // Assign a user to the occupied role
            var userId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = userId, ClerkId = $"c_{userId:N}", Email = $"u_{userId:N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });
            db.UserRoles.Add(
                new() { UserId = userId, RoleId = occupiedRole.Id, OrganizationId = DefaultOrganizationId });
            await db.SaveChangesAsync();

            var adminRole = await db.Roles.FirstAsync(r => r.Name == AppRoles.Admin);

            validRoleId = validRole.Id;
            occupiedRoleId = occupiedRole.Id;
            adminRoleId = adminRole.Id;
        });

        var request = new BatchDeleteRoleRequest
        {
            Items =
            [
                new() { Id = validRoleId, IfMatch = await GetConcurrencyTokenAsync<Role>(validRoleId) },
                new() { Id = occupiedRoleId, IfMatch = await GetConcurrencyTokenAsync<Role>(occupiedRoleId) },
                new() { Id = adminRoleId, IfMatch = await GetConcurrencyTokenAsync<Role>(adminRoleId) },
                new() { Id = Guid.NewGuid(), IfMatch = "0" }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.POSTAsync<BatchDeleteRoleEndpoint, BatchDeleteRoleRequest, BatchOperationResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(4);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(3);

        res.Successful.Any(s => s.Id == validRoleId).ShouldBeTrue();

        var occFailure = res.Failed.First(f => f.Index == 1);
        occFailure.Status.ShouldBe(409);
        occFailure.Errors["AssignedUsers"].ShouldContain("Cannot delete role with active users assigned.");

        var sysFailure = res.Failed.First(f => f.Index == 2);
        sysFailure.Status.ShouldBe(409);
        sysFailure.Errors["Name"].ShouldContain("System roles cannot be deleted.");

        var notFoundFailure = res.Failed.First(f => f.Index == 3);
        notFoundFailure.Status.ShouldBe(404);
    }
}