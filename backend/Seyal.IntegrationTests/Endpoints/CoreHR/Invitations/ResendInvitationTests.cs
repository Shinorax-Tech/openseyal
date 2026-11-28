using System.Net;
using Clerk.BackendAPI.Models.Operations;
using Clerk.BackendAPI.Utils.Retries;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Moq;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Invitations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;
using InvitationStatus = Seyal.Domain.Enums.InvitationStatus;
using Role = Seyal.Domain.Entities.Role;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Invitations;

public class ResendInvitationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task ResendInvitation_StaleToken_DoesNotCallProvider()
    {
        var invitation = await ExecuteDbContextAsync(async db =>
        {
            var role = await db.Roles.FirstAsync();
            var row = new Invitation
            {
                OrganizationId = DefaultOrganizationId, InvitedById = DefaultUserId, Email = "stale@test.com",
                Token = "stale", RoleAssignments = [new() { OrganizationId = DefaultOrganizationId, RoleId = role.Id }]
            };
            await OnboardingTestData.CompleteAsync(db, row);
            db.Invitations.Add(row);
            await db.SaveChangesAsync();

            return row;
        });
        var stale = invitation.xmin.ToString();
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Invitations.SingleAsync(i => i.Id == invitation.Id)).LastName = "Changed";
            await db.SaveChangesAsync();
        });
        var (response, _) = await CreateIdempotentClient(stale)
                                .POSTAsync<ResendInvitationEndpoint, ResendInvitationRequest, EmptyResponse>(
                                    new() { Id = invitation.Id });
        response.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        ClerkMock.Verify(c => c.Invitations.RevokeAsync(It.IsAny<string>(), It.IsAny<RetryConfig>()), Times.Never);
        ClerkMock.Verify(
            c => c.Invitations.CreateAsync(It.IsAny<CreateInvitationRequestBody>(), It.IsAny<RetryConfig>()),
            Times.Never);
    }

    [Fact]
    public async Task ResendInvitation_PendingStatus_Succeeds()
    {
        var clerkMock = ClerkMock;

        clerkMock
            .Setup(c => c.Invitations.RevokeAsync(It.IsAny<string>(), It.IsAny<RetryConfig>()))
            .ReturnsAsync(new RevokeInvitationResponse())
            .Verifiable();

        clerkMock
            .Setup(c => c.Invitations.CreateAsync(It.IsAny<CreateInvitationRequestBody>(), It.IsAny<RetryConfig>()))
            .ReturnsAsync(
                new CreateInvitationResponse
                {
                    Invitation = new() { Id = "new_clerk_token_123" }
                })
            .Verifiable();

        var oldInviteId = Guid.Empty;
        var email = $"resend_{Guid.NewGuid():N}@test.com";

        await ExecuteDbContextAsync(async db =>
        {
            var role = new Role { OrganizationId = DefaultOrganizationId, Name = $"ResendRole_{Guid.NewGuid():N}" };
            db.Roles.Add(role);

            var oldInvite = new Invitation
            {
                OrganizationId = DefaultOrganizationId,
                Email = email,
                FirstName = "Invited",
                LastName = "Employee",
                RoleAssignments = [new() { OrganizationId = DefaultOrganizationId, RoleId = role.Id }],
                InvitedById = DefaultUserId,
                Status = InvitationStatus.Pending,
                Token = "old_clerk_token"
            };
            await OnboardingTestData.CompleteAsync(db, oldInvite);
            oldInvite.Supervisors.Add(
                new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId });
            db.Invitations.Add(oldInvite);
            await db.SaveChangesAsync();
            oldInviteId = oldInvite.Id;
        });

        var request = new ResendInvitationRequest { Id = oldInviteId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<Invitation>(oldInviteId));

        var (rsp, res) =
            await client
                .POSTAsync<ResendInvitationEndpoint, ResendInvitationRequest, InvitationResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.Id.ShouldNotBe(oldInviteId);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag.ShouldNotBeNull();

        // Verify Old Invite
        var verifiedOld = await ExecuteDbContextAsync(async db =>
                              await db.Invitations.AsNoTracking().FirstAsync(i => i.Id == oldInviteId));
        verifiedOld.Status.ShouldBe(InvitationStatus.Cancelled);
        verifiedOld.RevokedAt.ShouldNotBeNull();

        // Verify New Invite
        var verifiedNew = await ExecuteDbContextAsync(async db =>
                              await db.Invitations.AsNoTracking().Include(i => i.RoleAssignments)
                                      .Include(i => i.Supervisors).FirstAsync(i => i.Id == res.Id));
        verifiedNew.DepartmentId.ShouldBe(verifiedOld.DepartmentId);
        verifiedNew.DesignationId.ShouldBe(verifiedOld.DesignationId);
        verifiedNew.ShiftId.ShouldBe(verifiedOld.ShiftId);
        verifiedNew.WorkWeekProfileId.ShouldBe(verifiedOld.WorkWeekProfileId);
        verifiedNew.RoleAssignments.Count.ShouldBe(1);
        verifiedNew.Supervisors.Single().SupervisorId.ShouldBe(DefaultEmployeeId);
        verifiedNew.Email.ShouldBe(email);
        verifiedNew.FirstName.ShouldBe("Invited");
        verifiedNew.LastName.ShouldBe("Employee");
        res.FirstName.ShouldBe("Invited");
        res.LastName.ShouldBe("Employee");
        verifiedNew.Status.ShouldBe(InvitationStatus.Pending);
        verifiedNew.Token.ShouldBe("new_clerk_token_123");

        clerkMock.Verify(c => c.Invitations.RevokeAsync("old_clerk_token", It.IsAny<RetryConfig>()), Times.Once);
        clerkMock.Verify(
            c => c.Invitations.CreateAsync(
                It.Is<CreateInvitationRequestBody>(r => r.EmailAddress == email),
                It.IsAny<RetryConfig>()),
            Times.Once);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task ResendInvitation_ClerkFailure_KeepsOldInvitationPending(bool revokeFails)
    {
        var clerkMock = ClerkMock;

        clerkMock
            .Setup(c => c.Invitations.CreateAsync(It.IsAny<CreateInvitationRequestBody>(), It.IsAny<RetryConfig>()))
            .ThrowsAsync(new("Clerk API resend failure"));

        if (revokeFails)
        {
            clerkMock.Setup(c => c.Invitations.RevokeAsync(It.IsAny<string>(), It.IsAny<RetryConfig>()))
                     .ThrowsAsync(new HttpRequestException("provider unavailable"));
        }

        var oldInviteId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var role = new Role { OrganizationId = DefaultOrganizationId, Name = $"ResendFailRole_{Guid.NewGuid():N}" };
            db.Roles.Add(role);

            var oldInvite = new Invitation
            {
                OrganizationId = DefaultOrganizationId,
                Email = $"resend_fail_{Guid.NewGuid():N}@test.com",
                RoleAssignments = [new() { OrganizationId = DefaultOrganizationId, RoleId = role.Id }],
                InvitedById = DefaultUserId,
                Status = InvitationStatus.Pending,
                Token = $"old_token_fail_{TestExecutionId}"
            };
            await OnboardingTestData.CompleteAsync(db, oldInvite);
            db.Invitations.Add(oldInvite);
            await db.SaveChangesAsync();
            oldInviteId = oldInvite.Id;
        });

        var request = new ResendInvitationRequest { Id = oldInviteId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<Invitation>(oldInviteId));

        var (rsp, _) =
            await client.POSTAsync<ResendInvitationEndpoint, ResendInvitationRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadGateway);

        clerkMock.Verify(
            c => c.Invitations.CreateAsync(It.IsAny<CreateInvitationRequestBody>(), It.IsAny<RetryConfig>()),
            revokeFails ? Times.Never() : Times.Once());

        // Verify Old Invite remains Pending (not cancelled)
        var verifiedOld = await ExecuteDbContextAsync(async db =>
                              await db.Invitations.AsNoTracking().FirstAsync(i => i.Id == oldInviteId));

        verifiedOld.Status.ShouldBe(InvitationStatus.Pending);
    }

    [Fact]
    public async Task ResendInvitation_ExpiredStatus_Succeeds()
    {
        var clerkMock = ClerkMock;

        clerkMock
            .Setup(c => c.Invitations.CreateAsync(It.IsAny<CreateInvitationRequestBody>(), It.IsAny<RetryConfig>()))
            .ReturnsAsync(
                new CreateInvitationResponse
                {
                    Invitation = new() { Id = "new_clerk_token_exp" }
                });

        var oldInviteId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var role = new Role { OrganizationId = DefaultOrganizationId, Name = $"ResendExpRole_{Guid.NewGuid():N}" };
            db.Roles.Add(role);

            var oldInvite = new Invitation
            {
                OrganizationId = DefaultOrganizationId,
                Email = $"resendexp_{Guid.NewGuid():N}@test.com",
                RoleAssignments = [new() { OrganizationId = DefaultOrganizationId, RoleId = role.Id }],
                InvitedById = DefaultUserId,
                Status = InvitationStatus.Expired,
                Token = "exp_clerk_token"
            };
            await OnboardingTestData.CompleteAsync(db, oldInvite);
            db.Invitations.Add(oldInvite);
            await db.SaveChangesAsync();
            oldInviteId = oldInvite.Id;
        });

        var request = new ResendInvitationRequest { Id = oldInviteId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<Invitation>(oldInviteId));

        var (rsp, res) =
            await client
                .POSTAsync<ResendInvitationEndpoint, ResendInvitationRequest, InvitationResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag.ShouldNotBeNull();

        var verifiedOld = await ExecuteDbContextAsync(async db =>
                              await db.Invitations.AsNoTracking().FirstAsync(i => i.Id == oldInviteId));
        verifiedOld.Status.ShouldBe(InvitationStatus.Cancelled);

        var verifiedNew = await ExecuteDbContextAsync(async db =>
                              await db.Invitations.AsNoTracking().FirstAsync(i => i.Id == res.Id));
        verifiedNew.Status.ShouldBe(InvitationStatus.Pending);

        clerkMock.Verify(c => c.Invitations.RevokeAsync("exp_clerk_token", It.IsAny<RetryConfig>()), Times.Once);
    }

    [Fact]
    public async Task ResendInvitation_AcceptedStatus_ReturnsBadRequest()
    {
        var oldInviteId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var role = new Role { OrganizationId = DefaultOrganizationId, Name = $"ResendAccRole_{Guid.NewGuid():N}" };
            db.Roles.Add(role);

            var oldInvite = new Invitation
            {
                OrganizationId = DefaultOrganizationId,
                Email = $"resendacc_{Guid.NewGuid():N}@test.com",
                RoleAssignments = [new() { OrganizationId = DefaultOrganizationId, RoleId = role.Id }],
                InvitedById = DefaultUserId,
                Status = InvitationStatus.Accepted,
                Token = "acc_clerk_token"
            };
            await OnboardingTestData.CompleteAsync(db, oldInvite);
            db.Invitations.Add(oldInvite);
            await db.SaveChangesAsync();
            oldInviteId = oldInvite.Id;
        });

        var request = new ResendInvitationRequest { Id = oldInviteId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<Invitation>(oldInviteId));

        var (rsp, _) =
            await client.POSTAsync<ResendInvitationEndpoint, ResendInvitationRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Cannot resend an invitation that is Accepted.");
    }
}