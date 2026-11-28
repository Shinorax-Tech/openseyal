using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Identity.Roles;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Identity.Roles;

public class DeleteRoleTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeleteRole_SoftDeleteCustomRole_Succeeds()
    {
        var roleId = Guid.Empty;
        var concurrencyToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var role = new Role { OrganizationId = DefaultOrganizationId, Name = $"ToSoftDelete-{Guid.NewGuid():N}" };
            db.Roles.Add(role);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);

            var freshRole = await db.Roles.AsNoTracking().FirstAsync(r => r.Id == role.Id);
            concurrencyToken = ConcurrencyTokenHelper.ToHeader(freshRole.xmin);
            roleId = role.Id;
        });

        var request = new DeleteRoleRequest { Id = roleId };
        var client = CreateIdempotentClient(concurrencyToken);

        // Act
        var (rsp, _) = await client.DELETEAsync<DeleteRoleEndpoint, DeleteRoleRequest, EmptyResponse>(request);

        // Assert
        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Verify entity cannot be found on a normal filtered query
        var active = await FindEntityAsync<Role>(roleId);
        active.ShouldBeNull();

        // Verify entity can be found on an unfiltered query and has its timestamp set
        var softDeleted = await FindEntityAsync<Role>(roleId, true);
        softDeleted.ShouldNotBeNull();
        softDeleted.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task DeleteRole_SystemRole_ReturnsConflict()
    {
        var systemRoleId = Guid.Empty;
        var concurrencyToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var systemRole =
                await db.Roles.FirstAsync(r => r.Name == AppRoles.HrManager, TestContext.Current.CancellationToken);
            concurrencyToken = ConcurrencyTokenHelper.ToHeader(systemRole.xmin);
            systemRoleId = systemRole.Id;
        });

        var request = new DeleteRoleRequest { Id = systemRoleId };
        var client = CreateIdempotentClient(concurrencyToken);

        // Act
        var (rsp, _) = await client.DELETEAsync<DeleteRoleEndpoint, DeleteRoleRequest, EmptyResponse>(request);

        // Assert
        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task DeleteRole_WithActiveUsers_ReturnsConflict()
    {
        var roleId = Guid.Empty;
        var concurrencyToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var role = new Role { OrganizationId = DefaultOrganizationId, Name = $"ActiveUserRole-{Guid.NewGuid():N}" };
            db.Roles.Add(role);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);

            var freshRole = await db.Roles.AsNoTracking().FirstAsync(r => r.Id == role.Id);
            concurrencyToken = ConcurrencyTokenHelper.ToHeader(freshRole.xmin);

            var userRole = new UserRole
                { UserId = DefaultUserId, RoleId = role.Id, OrganizationId = DefaultOrganizationId };
            db.UserRoles.Add(userRole);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            roleId = role.Id;
        });

        var request = new DeleteRoleRequest { Id = roleId };
        var client = CreateIdempotentClient(concurrencyToken);

        // Act
        var (rsp, _) = await client.DELETEAsync<DeleteRoleEndpoint, DeleteRoleRequest, EmptyResponse>(request);

        // Assert
        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("user(s) are currently assigned to it");
    }

    [Fact]
    public async Task DeleteRole_WithPendingInvitations_ReturnsConflict()
    {
        var roleId = Guid.Empty;
        var concurrencyToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var role = new Role { OrganizationId = DefaultOrganizationId, Name = $"PendingInvRole-{Guid.NewGuid():N}" };
            db.Roles.Add(role);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);

            var freshRole = await db.Roles.AsNoTracking().FirstAsync(r => r.Id == role.Id);
            concurrencyToken = ConcurrencyTokenHelper.ToHeader(freshRole.xmin);

            var invite = new Invitation
            {
                OrganizationId = DefaultOrganizationId,
                Email = $"invite-{Guid.NewGuid():N}@test.com",
                RoleAssignments = [new() { OrganizationId = DefaultOrganizationId, RoleId = role.Id }],
                InvitedById = DefaultUserId,
                ExpiresAt = DateTime.UtcNow.AddDays(1),
                Status = InvitationStatus.Pending,
                Token = Guid.NewGuid().ToString()
            };
            await OnboardingTestData.CompleteAsync(db, invite);
            db.Invitations.Add(invite);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            roleId = role.Id;
        });

        var request = new DeleteRoleRequest { Id = roleId };
        var client = CreateIdempotentClient(concurrencyToken);

        // Act
        var (rsp, _) = await client.DELETEAsync<DeleteRoleEndpoint, DeleteRoleRequest, EmptyResponse>(request);

        // Assert
        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("pending invitation(s) are using it");
    }
}