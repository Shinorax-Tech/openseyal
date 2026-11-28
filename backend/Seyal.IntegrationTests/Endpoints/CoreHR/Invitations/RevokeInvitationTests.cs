using System.Net;
using Clerk.BackendAPI.Models.Errors;
using Clerk.BackendAPI.Models.Operations;
using Clerk.BackendAPI.Utils.Retries;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Moq;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Invitations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;
using RevokeInvitationRequest = Seyal.Features.CoreHR.Invitations.RevokeInvitationRequest;
using Role = Seyal.Domain.Entities.Role;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Invitations;

public class RevokeInvitationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task RevokeInvitation_StaleVersion_PreservesInvitationWithoutCallingClerk()
    {
        var invitation = await ExecuteDbContextAsync(async db =>
        {
            var roleId = await db.Roles.Select(r => r.Id).FirstAsync();
            var invite = new Invitation
            {
                OrganizationId = DefaultOrganizationId, Email = $"stale_{TestExecutionId}@test.com",
                InvitedById = DefaultUserId, Token = $"stale_{TestExecutionId}",
                ExpiresAt = DateTime.UtcNow.AddDays(7),
                RoleAssignments = [new() { OrganizationId = DefaultOrganizationId, RoleId = roleId }]
            };
            await OnboardingTestData.CompleteAsync(db, invite);
            db.Invitations.Add(invite);
            await db.SaveChangesAsync();

            return invite;
        });
        var oldToken = invitation.xmin.ToString();
        await ExecuteDbContextAsync(async db =>
        {
            var invite = await db.Invitations.SingleAsync(i => i.Id == invitation.Id);
            invite.LastName = "Changed";
            await db.SaveChangesAsync();
        });

        using var client = CreateIdempotentClient(oldToken);
        var (response, _) =
            await client.DELETEAsync<RevokeInvitationEndpoint, RevokeInvitationRequest, EmptyResponse>(
                new() { Id = invitation.Id });
        response.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        (await ExecuteDbContextAsync(db => db.Invitations.IgnoreQueryFilters().AsNoTracking()
                                             .AnyAsync(i => i.Id == invitation.Id))).ShouldBeTrue();
        ClerkMock.Verify(c => c.Invitations.RevokeAsync(It.IsAny<string>(), It.IsAny<RetryConfig>()), Times.Never);
    }

    [Theory, InlineData(null), InlineData("invitation_already_revoked"), InlineData("resource_not_found")]
    public async Task RevokeInvitation_PendingStatus_Succeeds(string? providerError)
    {
        var clerkMock = ClerkMock;
        clerkMock
            .Setup(c => c.Invitations.RevokeAsync(It.IsAny<string>(), It.IsAny<RetryConfig>()))
            .ReturnsAsync(new RevokeInvitationResponse())
            .Verifiable();

        if (providerError != null)
        {
            clerkMock.Setup(c => c.Invitations.RevokeAsync(It.IsAny<string>(), It.IsAny<RetryConfig>()))
                     .ThrowsAsync(
                         new ClerkErrors(
                             new() { Errors = [new() { Code = providerError, Message = "Already unavailable" }] },
                             new(),
                             new(HttpStatusCode.BadRequest),
                             "{}"));
        }

        var inviteId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var role = new Role { OrganizationId = DefaultOrganizationId, Name = $"RevokeRole_{Guid.NewGuid():N}" };
            db.Roles.Add(role);

            var invite = new Invitation
            {
                OrganizationId = DefaultOrganizationId,
                Email = $"revoke_{Guid.NewGuid():N}@test.com",
                RoleAssignments = [new() { OrganizationId = DefaultOrganizationId, RoleId = role.Id }],
                Supervisors = [new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId }],
                InvitedById = DefaultUserId,
                Status = InvitationStatus.Pending,
                Token = $"clerk_token_to_revoke_{TestExecutionId}"
            };
            await OnboardingTestData.CompleteAsync(db, invite);
            db.Invitations.Add(invite);
            await db.SaveChangesAsync();
            inviteId = invite.Id;
        });

        var request = new RevokeInvitationRequest { Id = inviteId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<Invitation>(inviteId));

        var (rsp, _) =
            await client.DELETEAsync<RevokeInvitationEndpoint, RevokeInvitationRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await ExecuteDbContextAsync(async db =>
        {
            (await db.Invitations.IgnoreQueryFilters().AsNoTracking().AnyAsync(i => i.Id == inviteId)).ShouldBeFalse();
            (await db.InvitationRoles.AsNoTracking().AnyAsync(r => r.InvitationId == inviteId)).ShouldBeFalse();
            (await db.InvitationSupervisors.AsNoTracking().AnyAsync(s => s.InvitationId == inviteId)).ShouldBeFalse();
            (await db.AuditLogs.AsNoTracking().AnyAsync(a => a.EntityId == inviteId.ToString() &&
                                                             a.ActionType == AuditActionType.HardDeleted))
                .ShouldBeTrue();
        });

        clerkMock.Verify(
            c => c.Invitations.RevokeAsync($"clerk_token_to_revoke_{TestExecutionId}", It.IsAny<RetryConfig>()),
            Times.Once);
    }

    [Fact]
    public async Task RevokeInvitation_NotPending_ReturnsBadRequest()
    {
        var inviteId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var role = new Role { OrganizationId = DefaultOrganizationId, Name = $"RevokeRole2_{Guid.NewGuid():N}" };
            db.Roles.Add(role);

            var invite = new Invitation
            {
                OrganizationId = DefaultOrganizationId,
                Email = $"accepted_{Guid.NewGuid():N}@test.com",
                RoleAssignments = [new() { OrganizationId = DefaultOrganizationId, RoleId = role.Id }],
                InvitedById = DefaultUserId,
                Status = InvitationStatus.Accepted,
                Token = "clerk_token"
            };
            await OnboardingTestData.CompleteAsync(db, invite);
            db.Invitations.Add(invite);
            await db.SaveChangesAsync();
            inviteId = invite.Id;
        });

        var request = new RevokeInvitationRequest { Id = inviteId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<Invitation>(inviteId));

        var (rsp, _) =
            await client.DELETEAsync<RevokeInvitationEndpoint, RevokeInvitationRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Cannot revoke an invitation that is Accepted.");
    }

    [Fact]
    public async Task RevokeInvitation_ClerkThrowsException_KeepsPendingForRetry()
    {
        var clerkMock = ClerkMock;
        clerkMock
            .Setup(c => c.Invitations.RevokeAsync(It.IsAny<string>(), It.IsAny<RetryConfig>()))
            .ThrowsAsync(new("Clerk API failure"));

        var inviteId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var role = new Role { OrganizationId = DefaultOrganizationId, Name = $"RevokeRole3_{Guid.NewGuid():N}" };
            db.Roles.Add(role);

            var invite = new Invitation
            {
                OrganizationId = DefaultOrganizationId,
                Email = $"failclerk_{Guid.NewGuid():N}@test.com",
                RoleAssignments = [new() { OrganizationId = DefaultOrganizationId, RoleId = role.Id }],
                InvitedById = DefaultUserId,
                Status = InvitationStatus.Pending,
                Token = "clerk_token_fail"
            };
            await OnboardingTestData.CompleteAsync(db, invite);
            db.Invitations.Add(invite);
            await db.SaveChangesAsync();
            inviteId = invite.Id;
        });

        var request = new RevokeInvitationRequest { Id = inviteId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<Invitation>(inviteId));

        var (rsp, _) =
            await client.DELETEAsync<RevokeInvitationEndpoint, RevokeInvitationRequest, EmptyResponse>(request);

        var responseContent = await rsp.Content.ReadAsStringAsync();
        rsp.StatusCode.ShouldBe(HttpStatusCode.BadGateway, responseContent);

        var verifiedInvite = await ExecuteDbContextAsync(async db =>
                                 await db.Invitations.AsNoTracking().FirstAsync(i => i.Id == inviteId));
        verifiedInvite.Status.ShouldBe(InvitationStatus.Pending);
        verifiedInvite.RevokedAt.ShouldBeNull();
    }
}