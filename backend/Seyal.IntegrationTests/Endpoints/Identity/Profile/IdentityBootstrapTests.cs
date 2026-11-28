using System.Net;
using Clerk.BackendAPI.Models.Components;
using Clerk.BackendAPI.Models.Operations;
using Clerk.BackendAPI.Utils.Retries;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Npgsql;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Identity.Profile;
using Seyal.Features.Identity.Webhooks;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;
using InvitationStatus = Seyal.Domain.Enums.InvitationStatus;
using Invitation = Seyal.Domain.Entities.Invitation;
using User = Seyal.Domain.Entities.User;

namespace Seyal.IntegrationTests.Endpoints.Identity.Profile;

public class IdentityBootstrapTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private string ClerkId => $"bootstrap_{TestExecutionId}";
    private string Email => $"bootstrap_{TestExecutionId}@test.com";
    private DateTime Now => App.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;

    private HttpClient BootstrapClient()
        => CreateClient(client =>
        {
            client.DefaultRequestHeaders.Add("X-Test-ClerkId", ClerkId);
            client.DefaultRequestHeaders.Add("X-Test-UserId", "none");
            client.DefaultRequestHeaders.Add("X-Test-OrganizationId", "none");
            client.DefaultRequestHeaders.Add("X-Test-EmployeeId", "none");
            client.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
            client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });

    private async Task<Invitation> SeedInvitationAsync(InvitationStatus status = InvitationStatus.Pending,
                                                       bool expired = false)
        => await ExecuteDbContextAsync(async db =>
        {
            var roleId = await db.Roles.Where(r => r.Name == AppRoles.Employee).Select(r => r.Id).SingleAsync();
            var invitation = new Invitation
            {
                Email = Email, FirstName = "Invited", LastName = "Employee",
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId,
                RoleAssignments = [new() { OrganizationId = DefaultOrganizationId, RoleId = roleId }],
                InvitedById = DefaultUserId, Token = Guid.NewGuid().ToString(), Status = status,
                ExpiresAt = expired ? Now.AddDays(-1) : Now.AddDays(7)
            };
            await OnboardingTestData.CompleteAsync(db, invitation);
            db.Invitations.Add(invitation);
            await db.SaveChangesAsync();

            return invitation;
        });

    private ClerkWebhookData MockClerk(Guid? invitationId = null,
                                       string? email = null,
                                       bool verified = true,
                                       bool oauth = false)
    {
        var metadata = invitationId.HasValue
                           ? new Dictionary<string, object> { ["seyal_invitation_id"] = invitationId.Value.ToString() }
                           : [];
        ClerkMock.Setup(c => c.Users.GetAsync(ClerkId, It.IsAny<RetryConfig>())).ReturnsAsync(
            new GetUserResponse
            {
                User = new()
                {
                    Id = ClerkId, FirstName = "Provider", LastName = "Name", PrimaryEmailAddressId = "primary",
                    PublicMetadata = metadata,
                    EmailAddresses =
                    [
                        new()
                        {
                            Id = "primary", EmailAddressValue = email ?? Email,
                            Verification = oauth
                                               ? Verification.CreateVerificationFromOauth(
                                                   new() { Status = VerificationFromOauthVerificationStatus.Verified })
                                               : Verification.CreateVerificationTicket(
                                                   new()
                                                   {
                                                       Status = verified
                                                                    ? VerificationTicketVerificationStatus.Verified
                                                                    : VerificationTicketVerificationStatus.Unverified
                                                   })
                        }
                    ]
                }
            });
        ClerkMock.Setup(c => c.Users.UpdateMetadataAsync(
                     ClerkId,
                     It.IsAny<UpdateUserMetadataRequestBody>(),
                     It.IsAny<RetryConfig>()))
                 .ReturnsAsync(new UpdateUserMetadataResponse());

        return new()
        {
            Id = ClerkId, FirstName = "Provider", LastName = "Name", PrimaryEmailAddressId = "primary",
            PublicMetadata = metadata,
            EmailAddresses =
            [
                new()
                {
                    Id = "primary", EmailAddress = email ?? Email,
                    Verification = new() { Status = verified ? "verified" : "unverified" }
                }
            ]
        };
    }

    private void VerifyClerkFetch(Times times)
        => ClerkMock.Verify(c => c.Users.GetAsync(ClerkId, It.IsAny<RetryConfig>()), times);

    [Theory, InlineData(false), InlineData(true)]
    public async Task Bootstrap_RecreatedIdentity_OnlyDeletedEmailOwnerAllowsNewMembership(bool deleted)
    {
        var invitation = await SeedInvitationAsync();
        var oldClerkId = $"old_{ClerkId}";
        var oldUserId = await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                ClerkId = oldClerkId, Email = Email, FirstName = "Old", LastName = "Account",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();

            if (deleted)
            {
                db.Users.Remove(user);
                await db.SaveChangesAsync();
            }

            return user.Id;
        });
        var data = MockClerk(invitation.Id);
        var (response, result) =
            await BootstrapClient().POSTAsync<IdentityBootstrapEndpoint, IdentityBootstrapResponse>();
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.Status.ShouldBe(deleted ? IdentityBootstrapStatus.Ready : IdentityBootstrapStatus.InvitationUnavailable);

        await ExecuteDbContextAsync(async db =>
        {
            var oldUser = await db.Users.IgnoreQueryFilters().AsNoTracking().SingleAsync(u => u.Id == oldUserId);
            oldUser.ClerkId.ShouldBe(oldClerkId);
            oldUser.OrganizationId.ShouldBe(DefaultOrganizationId);
            oldUser.FirstName.ShouldBe("Old");
            (oldUser.DeletedAt != null).ShouldBe(deleted);
            (await db.Invitations.AsNoTracking().SingleAsync(i => i.Id == invitation.Id)).Status.ShouldBe(
                deleted ? InvitationStatus.Accepted : InvitationStatus.Pending);
            (await db.Users.AsNoTracking().CountAsync(u => u.Email == Email)).ShouldBe(1);
        });

        if (deleted)
        {
            result.UserId.ShouldNotBe(oldUserId);
            result.EmployeeId.ShouldNotBeNull();
            using var scope = App.Services.CreateScope();

            // A delayed webhook for the deleted Clerk identity must never restore its access.
            var replay = await scope.ServiceProvider.GetRequiredService<ClerkUserProvisioningService>()
                                    .ProvisionAsync(data with { Id = oldClerkId }, default);
            replay.Status.ShouldBe(IdentityBootstrapStatus.InvitationUnavailable);
            replay.UserId.ShouldBeNull();
            replay.OrganizationId.ShouldBeNull();
        }
        else
            result.UserId.ShouldBeNull();
    }

    [Fact]
    public async Task Bootstrap_FullSnapshot_ProvisionsAssignmentMultipleRolesAndSupervisorAtomically()
    {
        var invitation = await SeedInvitationAsync();
        await ExecuteDbContextAsync(async db =>
        {
            var tracked = await db.Invitations.Include(i => i.RoleAssignments).SingleAsync(i => i.Id == invitation.Id);
            var roleId = tracked.RoleAssignments.Single().RoleId;
            tracked.RoleAssignments.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, RoleId = roleId,
                    BranchId = DefaultBranchId, DepartmentId = tracked.DepartmentId
                });
            tracked.Supervisors.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId,
                    Type = SupervisorType.Primary
                });
            await db.SaveChangesAsync();
        });
        MockClerk(invitation.Id);
        var (response, result) =
            await BootstrapClient().POSTAsync<IdentityBootstrapEndpoint, IdentityBootstrapResponse>();
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.Status.ShouldBe(IdentityBootstrapStatus.Ready);
        await ExecuteDbContextAsync(async db =>
        {
            var assignment =
                await db.EmployeeAssignments.AsNoTracking().SingleAsync(a => a.EmployeeId == result.EmployeeId);
            assignment.EffectiveFrom.ShouldBe(invitation.JoinedAt!.Value);
            assignment.BranchId.ShouldBe(DefaultBranchId);
            assignment.DepartmentId.ShouldBe(invitation.DepartmentId);
            assignment.DesignationId.ShouldBe(invitation.DesignationId);
            assignment.ShiftId.ShouldBe(invitation.ShiftId);
            assignment.WorkWeekProfileId.ShouldBe(invitation.WorkWeekProfileId);
            (await db.UserRoles.AsNoTracking().CountAsync(r => r.UserId == result.UserId)).ShouldBe(2);
            var supervisor =
                await db.EmployeeSupervisors.AsNoTracking().SingleAsync(s => s.EmployeeId == result.EmployeeId);
            supervisor.SupervisorId.ShouldBe(DefaultEmployeeId);
            (await db.Invitations.AsNoTracking().SingleAsync(i => i.Id == invitation.Id)).Status.ShouldBe(
                InvitationStatus.Accepted);
        });
        VerifyClerkFetch(Times.Once());
    }

    [Theory, InlineData("shift"), InlineData("supervisor"), InlineData("code")]
    public async Task Bootstrap_ChangedConfiguration_LeavesInvitationPendingWithoutMembership(string changed)
    {
        var invitation = await SeedInvitationAsync();
        await ExecuteDbContextAsync(async db =>
        {
            if (changed == "shift")
                db.Shifts.Remove(await db.Shifts.SingleAsync(s => s.Id == invitation.ShiftId));
            else if (changed == "supervisor")
            {
                var tracked = await db.Invitations.SingleAsync(i => i.Id == invitation.Id);
                tracked.Supervisors.Add(
                    new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId });
                var employee = await db.Employees.SingleAsync(e => e.Id == DefaultEmployeeId);
                employee.Status = EmployeeStatus.Inactive;
            }
            else
            {
                var tracked = await db.Invitations.SingleAsync(i => i.Id == invitation.Id);
                tracked.CustomEmployeeCode = "COLLISION";
                var employee = await db.Employees.SingleAsync(e => e.Id == DefaultEmployeeId);
                employee.EmployeeCode = "COLLISION";
            }
            await db.SaveChangesAsync();
        });
        MockClerk(invitation.Id);
        var (_, result) = await BootstrapClient().POSTAsync<IdentityBootstrapEndpoint, IdentityBootstrapResponse>();
        result.Status.ShouldBe(IdentityBootstrapStatus.InvitationUnavailable);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Invitations.AsNoTracking().SingleAsync(i => i.Id == invitation.Id)).Status.ShouldBe(
                InvitationStatus.Pending);
            (await db.Employees.AsNoTracking().CountAsync(e => e.UserId == result.UserId)).ShouldBe(0);
            (await db.Users.IgnoreQueryFilters().AnyAsync(u => u.ClerkId == ClerkId)).ShouldBeFalse();
        });
        VerifyClerkFetch(Times.Once());
    }

    [Theory, InlineData(InvitationStatus.Pending, false, true, true),
     InlineData(InvitationStatus.Pending, true, true, true), InlineData(InvitationStatus.Accepted, false, true, true),
     InlineData(InvitationStatus.Cancelled, false, true, true),
     InlineData(InvitationStatus.Pending, false, false, true), InlineData(InvitationStatus.Pending, false, true, false)]
    public async Task Bootstrap_ExistingMember_DoesNotConsumeAnotherInvitation(InvitationStatus invitationStatus,
                                                                               bool expired,
                                                                               bool verified,
                                                                               bool matchingEmail)
    {
        var invitation = await SeedInvitationAsync(invitationStatus, expired);
        var memberOrganizationId = DefaultOrganizationId;
        var memberId = await ExecuteDbContextAsync(async db =>
        {
            var member = new User
            {
                ClerkId = ClerkId, Email = Email, FirstName = "Existing", LastName = "Member",
                OrganizationId = memberOrganizationId
            };
            db.Users.Add(member);
            db.Employees.Add(
                new()
                {
                    OrganizationId = memberOrganizationId, UserId = member.Id,
                    Status = EmployeeStatus.Active, JoinedAt = DateOnly.FromDateTime(Now)
                });
            await db.SaveChangesAsync();

            return member.Id;
        });
        MockClerk(invitation.Id, matchingEmail ? Email : $"other_{Email}", verified);
        var (response, result) =
            await BootstrapClient().POSTAsync<IdentityBootstrapEndpoint, IdentityBootstrapResponse>();
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.Status.ShouldBe(IdentityBootstrapStatus.Ready);
        result.UserId.ShouldBe(memberId);
        result.OrganizationId.ShouldBe(memberOrganizationId);
        result.EmployeeId.ShouldNotBeNull();
        await ExecuteDbContextAsync(async db =>
        {
            var saved = await db.Invitations.AsNoTracking().SingleAsync(i => i.Id == invitation.Id);
            saved.Status.ShouldBe(invitationStatus);
            var member = await db.Users.AsNoTracking().SingleAsync(u => u.Id == memberId);
            member.OrganizationId.ShouldBe(memberOrganizationId);
            member.FirstName.ShouldBe("Existing");
            member.LastName.ShouldBe("Member");
            (await db.Employees.AsNoTracking().CountAsync(e => e.UserId == memberId)).ShouldBe(1);
            (await db.UserRoles.AsNoTracking().CountAsync(r => r.UserId == memberId)).ShouldBe(0);
        });
        ClerkMock.Verify(
            c => c.Users.UpdateMetadataAsync(
                ClerkId,
                It.IsAny<UpdateUserMetadataRequestBody>(),
                It.IsAny<RetryConfig>()),
            Times.Never);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Bootstrap_BeforeWebhook_CreatesMembershipAndImmediatelyServesMe(bool oauth)
    {
        var invitation = await SeedInvitationAsync();
        MockClerk(invitation.Id, oauth: oauth);
        var (rsp, result) = await BootstrapClient().POSTAsync<IdentityBootstrapEndpoint, IdentityBootstrapResponse>();
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.Status.ShouldBe(IdentityBootstrapStatus.Ready);
        result.OrganizationId.ShouldBe(DefaultOrganizationId);
        result.EmployeeId.ShouldNotBeNull();
        VerifyClerkFetch(Times.Once());
        ClerkMock.Verify(
            c => c.Users.UpdateMetadataAsync(
                ClerkId,
                It.Is<UpdateUserMetadataRequestBody>(b
                    => b.PublicMetadata!["employee_id"].ToString() == result.EmployeeId.ToString()),
                It.IsAny<RetryConfig>()),
            Times.Once);

        var profileClient = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-ClerkId", ClerkId);
            c.DefaultRequestHeaders.Add("X-Test-UserId", result.UserId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OrganizationId", result.OrganizationId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", result.EmployeeId.ToString());
        });
        var (meRsp, me) = await profileClient.GETAsync<GetMeEndpoint, MeResponse>();
        meRsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        me.FirstName.ShouldBe("Invited");
        me.LastName.ShouldBe("Employee");
        me.EmployeeId.ShouldBe(result.EmployeeId);
        me.Roles.ShouldContain(AppRoles.Employee);
        await ExecuteDbContextAsync(async db =>
        {
            var saved = await db.Invitations.AsNoTracking().SingleAsync(i => i.Id == invitation.Id);
            saved.Status.ShouldBe(InvitationStatus.Accepted);
            saved.AcceptedAt.ShouldNotBeNull();
        });
    }

    [Fact]
    public async Task Bootstrap_ConcurrentWithWebhookAndReplay_AllocatesExactlyOnceAndPreservesNames()
    {
        var invitation = await SeedInvitationAsync();
        await ExecuteDbContextAsync(async db =>
        {
            db.LeavePolicies.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Type = LeavePolicyType.Casual,
                    AccrualRate = 2, MaxBalance = 20
                });
            await db.SaveChangesAsync();
        });
        var data = MockClerk(invitation.Id);
        var webhook = new ClerkWebhookEvent { Type = "user.created", Object = "event", Data = data };
        var bootstrap = BootstrapClient().POSTAsync<IdentityBootstrapEndpoint, IdentityBootstrapResponse>();
        var webhookClient = CreateClient();
        var webhookRoute = webhookClient.GetTestUrlFor<ClerkWebhookEndpoint>(webhook, true);
        var webhookTask = webhookClient.POSTAsync<ClerkWebhookEvent, EmptyResponse>(webhookRoute, webhook);
        await Task.WhenAll(bootstrap, webhookTask);
        var (bootstrapResponse, initial) = await bootstrap;
        var (webhookResponse, _) = await webhookTask;
        bootstrapResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        webhookResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        var (_, replay) = await BootstrapClient().POSTAsync<IdentityBootstrapEndpoint, IdentityBootstrapResponse>();
        replay.EmployeeId.ShouldBe(initial.EmployeeId);
        var (updated, _) = await webhookClient.POSTAsync<ClerkWebhookEvent, EmptyResponse>(
                               webhookRoute,
                               webhook with
                               {
                                   Type = "user.updated", Data = data with { FirstName = null, LastName = "Other" }
                               });
        updated.StatusCode.ShouldBe(HttpStatusCode.OK);
        VerifyClerkFetch(Times.Exactly(2));
        ClerkMock.Verify(
            c => c.Users.UpdateMetadataAsync(
                ClerkId,
                It.IsAny<UpdateUserMetadataRequestBody>(),
                It.IsAny<RetryConfig>()),
            Times.Once);
        await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.AsNoTracking().SingleAsync(u => u.ClerkId == ClerkId);
            user.FirstName.ShouldBe("Invited");
            user.LastName.ShouldBe("Employee");
            (await db.Employees.AsNoTracking().CountAsync(e => e.UserId == user.Id)).ShouldBe(1);
            (await db.UserRoles.AsNoTracking().CountAsync(r => r.UserId == user.Id)).ShouldBe(1);
            var employeeId = replay.EmployeeId!.Value;
            (await db.LeaveBalances.AsNoTracking().CountAsync(b => b.EmployeeId == employeeId)).ShouldBe(1);
            (await db.LeaveTransactions.AsNoTracking().CountAsync(t => t.EmployeeId == employeeId)).ShouldBe(1);
        });
    }

    [Theory, InlineData(InvitationStatus.Cancelled, false), InlineData(InvitationStatus.Rejected, false),
     InlineData(InvitationStatus.Pending, true), InlineData(InvitationStatus.Accepted, false)]
    public async Task Bootstrap_UnavailableInvitation_DoesNotCreateMembership(InvitationStatus status, bool expired)
    {
        var invitation = await SeedInvitationAsync(status, expired);
        MockClerk(invitation.Id);
        var (rsp, result) = await BootstrapClient().POSTAsync<IdentityBootstrapEndpoint, IdentityBootstrapResponse>();
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.Status.ShouldBe(IdentityBootstrapStatus.InvitationUnavailable);
        result.OrganizationId.ShouldBeNull();
        result.EmployeeId.ShouldBeNull();
        VerifyClerkFetch(Times.Once());
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Employees.AsNoTracking().CountAsync(e => e.UserId == result.UserId)).ShouldBe(0);
            var saved = await db.Invitations.AsNoTracking().SingleAsync(i => i.Id == invitation.Id);
            saved.Status.ShouldBe(status);
        });
    }

    [Theory, InlineData(false, false), InlineData(true, true)]
    public async Task Bootstrap_MismatchedOrUnverifiedEmail_DoesNotAccept(bool matchingEmail, bool unverified)
    {
        var invitation = await SeedInvitationAsync();
        MockClerk(invitation.Id, matchingEmail ? Email : $"other_{Email}", !unverified);
        var (_, result) = await BootstrapClient().POSTAsync<IdentityBootstrapEndpoint, IdentityBootstrapResponse>();
        result.Status.ShouldBe(IdentityBootstrapStatus.InvitationUnavailable);
        result.OrganizationId.ShouldBeNull();
        VerifyClerkFetch(Times.Once());
        await ExecuteDbContextAsync(async db =>
            (await db.Invitations.AsNoTracking().SingleAsync(i => i.Id == invitation.Id))
            .Status.ShouldBe(InvitationStatus.Pending));
    }

    [Fact]
    public async Task Provisioning_ConcurrentRunsCreateOneWorkspaceAndOwner()
    {
        var ct = TestContext.Current.CancellationToken;
        await ExecuteDbContextAsync(db =>
            db.Database.ExecuteSqlRawAsync("""TRUNCATE TABLE "Organizations", "Users" CASCADE""", ct));
        MockClerk();
        var config = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Provisioning:Name"] = "Test Workspace",
                ["Provisioning:Timezone"] = "UTC",
                ["Provisioning:Type"] = "PrivateLimited",
                ["Provisioning:OwnerClerkId"] = ClerkId
            }).Build();

        using var first = App.Services.CreateScope();
        using var second = App.Services.CreateScope();
        var organizationIds = await Task.WhenAll(
                                  WorkspaceProvisioning.RunAsync(first.ServiceProvider, config, ct),
                                  WorkspaceProvisioning.RunAsync(second.ServiceProvider, config, ct));
        var organizationId = organizationIds[0];
        organizationIds[1].ShouldBe(organizationId);

        using var verify = App.Services.CreateScope();
        var db = verify.ServiceProvider.GetRequiredService<AppDbContext>();
        var organization = await db.Organizations.SingleAsync(ct);
        var owner = await db.Users.SingleAsync(ct);
        organization.Id.ShouldBe(organizationId);
        organization.OwnerId.ShouldBe(owner.Id);
        owner.ClerkId.ShouldBe(ClerkId);
        owner.OrganizationId.ShouldBe(organizationId);
        (await db.Employees.SingleAsync(ct)).UserId.ShouldBe(owner.Id);
        (await db.UserRoles.Include(assignment => assignment.Role).SingleAsync(ct)).Role.Name.ShouldBe(AppRoles.Admin);
        (await db.LeavePolicies.AnyAsync(ct)).ShouldBeTrue();
        VerifyClerkFetch(Times.Once());
    }

    [Fact]
    public async Task ProvisionedDatabase_RejectsSecondWorkspaceAndUserWithoutMembership()
    {
        var ct = TestContext.Current.CancellationToken;
        using var scope = App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var memberId = Guid.NewGuid();
        await db.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO "Users" ("Id", "OrganizationId", "ClerkId", "Email", "FirstName", "LastName", "CreatedAt", "UpdatedAt")
             VALUES ({memberId}, {DefaultOrganizationId}, 'test-member', 'test-member@example.com', '', '', now(), now())
             """,
            ct);

        var secondOrg = await Should.ThrowAsync<PostgresException>(() => db.Database.ExecuteSqlAsync(
                            $"""
                             INSERT INTO "Organizations" ("Id", "OwnerId", "Name", "Timezone", "Type", "Status", "CreatedAt", "UpdatedAt")
                             VALUES ({Guid.NewGuid()}, {memberId}, 'Second Workspace', 'UTC', 'PrivateLimited', 'Active', now(), now())
                             """,
                            ct));
        secondOrg.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
        secondOrg.ConstraintName.ShouldBe("IX_Organizations_Singleton");

        var orphan = await Should.ThrowAsync<PostgresException>(() => db.Database.ExecuteSqlAsync(
                         $"""
                          INSERT INTO "Users" ("Id", "ClerkId", "Email", "FirstName", "LastName", "CreatedAt", "UpdatedAt")
                          VALUES ({Guid.NewGuid()}, 'test-orphan', 'test-orphan@example.com', '', '', now(), now())
                          """,
                         ct));
        orphan.SqlState.ShouldBe(PostgresErrorCodes.NotNullViolation);
        orphan.ColumnName.ShouldBe("OrganizationId");
    }

    [Fact]
    public async Task Bootstrap_UninvitedAccount_DoesNotCreateLocalUser()
    {
        MockClerk();
        var (rsp, result) = await BootstrapClient().POSTAsync<IdentityBootstrapEndpoint, IdentityBootstrapResponse>();
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.Status.ShouldBe(IdentityBootstrapStatus.InvitationUnavailable);
        result.UserId.ShouldBeNull();
        result.OrganizationId.ShouldBeNull();
        VerifyClerkFetch(Times.Once());
        await ExecuteDbContextAsync(async db =>
            (await db.Users.IgnoreQueryFilters().AnyAsync(u => u.ClerkId == ClerkId)).ShouldBeFalse());
    }

    [Fact]
    public async Task Bootstrap_ProviderFailure_ReturnsRetryableBadGatewayWithoutCreatingUser()
    {
        ClerkMock.Setup(c => c.Users.GetAsync(ClerkId, It.IsAny<RetryConfig>())).ThrowsAsync(new("Unavailable"));
        var (rsp, _) = await BootstrapClient().POSTAsync<IdentityBootstrapEndpoint, EmptyResponse>();
        rsp.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        VerifyClerkFetch(Times.Once());
        await ExecuteDbContextAsync(async db =>
            (await db.Users.AsNoTracking().CountAsync(u => u.ClerkId == ClerkId)).ShouldBe(0));
    }

    [Fact]
    public async Task Bootstrap_ProviderMetadataWriteFails_StillCommitsMembership()
    {
        var invitation = await SeedInvitationAsync();
        MockClerk(invitation.Id);
        ClerkMock.Setup(c => c.Users.UpdateMetadataAsync(
            ClerkId,
            It.IsAny<UpdateUserMetadataRequestBody>(),
            It.IsAny<RetryConfig>())).ThrowsAsync(new("Unavailable"));
        var (response, result) =
            await BootstrapClient().POSTAsync<IdentityBootstrapEndpoint, IdentityBootstrapResponse>();
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.Status.ShouldBe(IdentityBootstrapStatus.Ready);
        result.OrganizationId.ShouldBe(DefaultOrganizationId);
        VerifyClerkFetch(Times.Once());
        ClerkMock.Verify(
            c => c.Users.UpdateMetadataAsync(
                ClerkId,
                It.IsAny<UpdateUserMetadataRequestBody>(),
                It.IsAny<RetryConfig>()),
            Times.Once);
        await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.AsNoTracking().SingleAsync(u => u.ClerkId == ClerkId);
            user.OrganizationId.ShouldBe(DefaultOrganizationId);
            (await db.Employees.AsNoTracking().SingleAsync(e => e.UserId == user.Id)).Id.ShouldBe(
                result.EmployeeId!.Value);
        });
    }
}