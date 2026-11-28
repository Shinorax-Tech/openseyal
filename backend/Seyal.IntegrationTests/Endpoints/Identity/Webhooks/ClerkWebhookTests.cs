using System.Net;
using Clerk.BackendAPI;
using Clerk.BackendAPI.Models.Operations;
using Clerk.BackendAPI.Utils.Retries;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Svix.Exceptions;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Identity.Webhooks;

public class ClerkWebhookTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private string WebhookRoute => "/api/v1/webhooks/clerk";

    private Mock<IWebhookVerifier> GetWebhookVerifierMock()
        => WebhookVerifierMock;

    private Mock<IClerkBackendApi> GetClerkMock()
        => ClerkMock;

    [Fact]
    public async Task Webhook_InvalidSignature_ReturnsUnauthorized()
    {
        // Arrange
        var verifierMock = GetWebhookVerifierMock();
        verifierMock.Reset();
        verifierMock
            .Setup(v => v.Verify(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IHeaderDictionary>()))
            .Throws(new WebhookVerificationException("Signature verification failed."));

        var client = CreateClient();
        var payload = new ClerkWebhookEvent
        {
            Type = "user.created",
            Object = "event",
            Data = new() { Id = "unauthorized_user" }
        };

        // Act
        var response = await client.PostAsJsonAsync(WebhookRoute, payload);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Webhook_UserCreated_WithNoInvitation_DoesNotCreateLocalUser()
    {
        // Arrange
        var verifierMock = GetWebhookVerifierMock();
        verifierMock.Reset();
        verifierMock.Setup(v =>
            v.Verify(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IHeaderDictionary>()));

        var targetClerkId = "clerk_user_uninvited";
        var email = "uninvited@seyal.com";

        var payload = new ClerkWebhookEvent
        {
            Type = "user.created",
            Object = "event",
            Data = new()
            {
                Id = targetClerkId,
                FirstName = "Jane",
                LastName = "Doe",
                PrimaryEmailAddressId = "em_1",
                EmailAddresses =
                    [new() { Id = "em_1", EmailAddress = email, Verification = new() { Status = "verified" } }]
            }
        };

        var client = CreateClient();

        // Act
        var response = await client.PostAsJsonAsync(WebhookRoute, payload);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        var user = await ExecuteDbContextAsync(async db =>
                       await db.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.ClerkId == targetClerkId));

        user.ShouldBeNull();
    }

    [Fact]
    public async Task Webhook_UserCreated_WithValidInvitation_LinksOrganizationAndRole_SyncsToClerk()
    {
        // Arrange
        var verifierMock = GetWebhookVerifierMock();
        verifierMock.Reset();
        verifierMock.Setup(v =>
            v.Verify(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IHeaderDictionary>()));

        var clerkMock = GetClerkMock();
        clerkMock.Reset();

        var invitationId = Guid.Empty;
        var roleId = Guid.Empty;

        await ExecuteDbContextAsync(async setupDb =>
        {
            var role = new Role { OrganizationId = DefaultOrganizationId, Name = "GuestRole" };
            setupDb.Roles.Add(role);

            var invitation = new Invitation
            {
                FirstName = "Invitee",
                LastName = "Employee",
                OrganizationId = DefaultOrganizationId,
                Email = "invitee@seyal.com",
                RoleAssignments = [new() { OrganizationId = DefaultOrganizationId, RoleId = role.Id }],
                InvitedById = DefaultUserId,
                ExpiresAt = DateTime.UtcNow.AddDays(7),
                Status = InvitationStatus.Pending,
                Token = "pending_clerk_id"
            };
            await OnboardingTestData.CompleteAsync(setupDb, invitation);
            setupDb.Invitations.Add(invitation);
            await setupDb.SaveChangesAsync();

            invitationId = invitation.Id;
            roleId = role.Id;
        });

        var invitedClerkId = "clerk_invited_user";

        using (var cacheScope = App.Services.CreateScope())
        {
            var cache = cacheScope.ServiceProvider.GetRequiredService<IDistributedCache>();
            await cache.SetStringAsync($"user:context:{invitedClerkId}", "stale_context");
        }

        var payload = new ClerkWebhookEvent
        {
            Type = "user.created",
            Object = "event",
            Data = new()
            {
                Id = invitedClerkId,
                FirstName = "Invitee",
                LastName = "Employee",
                PrimaryEmailAddressId = "em_2",
                EmailAddresses =
                [
                    new()
                    {
                        Id = "em_2", EmailAddress = "invitee@seyal.com", Verification = new() { Status = "verified" }
                    }
                ],
                PublicMetadata = new()
                {
                    { "seyal_invitation_id", invitationId.ToString() }
                }
            }
        };

        clerkMock
            .Setup(c => c.Users.UpdateMetadataAsync(
                invitedClerkId,
                It.IsAny<UpdateUserMetadataRequestBody>(),
                It.IsAny<RetryConfig>()))
            .ReturnsAsync(new UpdateUserMetadataResponse())
            .Verifiable();

        var client = CreateClient();

        // Act
        var response = await client.PostAsJsonAsync(WebhookRoute, payload);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        using (var cacheScope = App.Services.CreateScope())
        {
            var cache = cacheScope.ServiceProvider.GetRequiredService<IDistributedCache>();
            var cachedContext = await cache.GetStringAsync($"user:context:{invitedClerkId}");
            cachedContext.ShouldBeNull();
        }

        await ExecuteDbContextAsync(async checkDb =>
        {
            var user = await checkDb.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.ClerkId == invitedClerkId);
            user.ShouldNotBeNull();
            user.OrganizationId.ShouldBe(DefaultOrganizationId);

            var employee = await checkDb.Employees.IgnoreQueryFilters().AsNoTracking().Include(e => e.Assignments)
                                        .FirstOrDefaultAsync(e => e.UserId == user.Id);
            employee.ShouldNotBeNull();
            employee.OrganizationId.ShouldBe(DefaultOrganizationId);
            employee.BranchId.ShouldBe(DefaultBranchId);
            employee.EmployeeCode.ShouldNotBeNullOrWhiteSpace();

            var userRoleAssignment =
                await checkDb.UserRoles.FirstOrDefaultAsync(ur => ur.UserId == user.Id && ur.RoleId == roleId);
            userRoleAssignment.ShouldNotBeNull();
            userRoleAssignment.OrganizationId.ShouldBe(DefaultOrganizationId);

            var updatedInvitation =
                await checkDb.Invitations.IgnoreQueryFilters().FirstOrDefaultAsync(i => i.Id == invitationId);
            updatedInvitation.ShouldNotBeNull();
            updatedInvitation.Status.ShouldBe(InvitationStatus.Accepted);
            updatedInvitation.AcceptedAt.ShouldNotBeNull();

            clerkMock.Verify(
                c => c.Users.UpdateMetadataAsync(
                    invitedClerkId,
                    It.Is<UpdateUserMetadataRequestBody>(body =>
                        body.PublicMetadata != null &&
                        body.PublicMetadata["seyal_user_id"].ToString() == user.Id.ToString() &&
                        body.PublicMetadata["organization_id"].ToString() == DefaultOrganizationId.ToString() &&
                        body.PublicMetadata["employee_id"].ToString() == employee.Id.ToString()),
                    It.IsAny<RetryConfig>()),
                Times.Once);
        });
    }

    [Fact]
    public async Task Webhook_UserCreated_WithInvitationCustomCode_AssignsCodeAndBranch()
    {
        var verifierMock = GetWebhookVerifierMock();
        verifierMock.Reset();
        verifierMock.Setup(v =>
            v.Verify(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IHeaderDictionary>()));

        var clerkMock = GetClerkMock();
        clerkMock.Reset();

        var invitationId = Guid.Empty;
        var branchId = Guid.Empty;
        var roleId = Guid.Empty;
        var targetClerkId = $"clerk_custom_{Guid.NewGuid():N}";
        var customCode = "CUSTOM-999";

        await ExecuteDbContextAsync(async db =>
        {
            var role = new Role { OrganizationId = DefaultOrganizationId, Name = $"CustomRole_{Guid.NewGuid():N}" };
            var branch = new Branch
            {
                OrganizationId = DefaultOrganizationId, Name = "Custom Branch", Code = $"CB-{Guid.NewGuid():N}"[..10]
            };
            db.Roles.Add(role);
            db.Branches.Add(branch);

            var invitation = new Invitation
            {
                FirstName = "Invitee",
                LastName = "Employee",
                OrganizationId = DefaultOrganizationId,
                Email = "customcode@seyal.com",
                RoleAssignments = [new() { OrganizationId = DefaultOrganizationId, RoleId = role.Id }],
                BranchId = branch.Id,
                CustomEmployeeCode = customCode,
                InvitedById = DefaultUserId,
                ExpiresAt = DateTime.UtcNow.AddDays(7),
                Status = InvitationStatus.Pending,
                Token = "tok_custom"
            };
            await OnboardingTestData.CompleteAsync(db, invitation);
            db.Invitations.Add(invitation);
            await db.SaveChangesAsync();

            invitationId = invitation.Id;
            branchId = branch.Id;
            roleId = role.Id;
        });

        clerkMock
            .Setup(c => c.Users.UpdateMetadataAsync(
                targetClerkId,
                It.IsAny<UpdateUserMetadataRequestBody>(),
                It.IsAny<RetryConfig>()))
            .ReturnsAsync(new UpdateUserMetadataResponse());

        var payload = new ClerkWebhookEvent
        {
            Type = "user.created",
            Object = "event",
            Data = new()
            {
                Id = targetClerkId,
                FirstName = "Custom",
                LastName = "Employee",
                PrimaryEmailAddressId = "em_c",
                EmailAddresses =
                [
                    new()
                    {
                        Id = "em_c", EmailAddress = "customcode@seyal.com", Verification = new() { Status = "verified" }
                    }
                ],
                PublicMetadata = new()
                {
                    { "seyal_invitation_id", invitationId.ToString() }
                }
            }
        };

        var client = CreateClient();

        var response = await client.PostAsJsonAsync(WebhookRoute, payload);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.ClerkId == targetClerkId);
            var employee = await db.Employees.Include(e => e.Assignments).IgnoreQueryFilters()
                                   .FirstAsync(e => e.UserId == user.Id);

            employee.BranchId.ShouldBe(branchId);
            employee.EmployeeCode.ShouldBe(customCode);
        });
    }

    [Fact]
    public async Task Webhook_UserCreated_WithInvitationBranch_AutoGeneratesEmployeeCode()
    {
        var verifierMock = GetWebhookVerifierMock();
        verifierMock.Reset();
        verifierMock.Setup(v =>
            v.Verify(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IHeaderDictionary>()));

        var clerkMock = GetClerkMock();
        clerkMock.Reset();

        var invitationId = Guid.Empty;
        var branchId = Guid.Empty;
        var targetClerkId = $"clerk_autogen_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            var role = new Role { OrganizationId = DefaultOrganizationId, Name = $"AutoGenRole_{Guid.NewGuid():N}" };
            var branch = new Branch
            {
                OrganizationId = DefaultOrganizationId,
                Name = "Auto Branch",
                Code = "AUT",
                EmployeeCodePattern = "{BRANCH_CODE}-{SEQ:4}"
            };
            db.Roles.Add(role);
            db.Branches.Add(branch);

            var invitation = new Invitation
            {
                FirstName = "Invitee",
                LastName = "Employee",
                OrganizationId = DefaultOrganizationId,
                Email = "autogen@seyal.com",
                RoleAssignments = [new() { OrganizationId = DefaultOrganizationId, RoleId = role.Id }],
                BranchId = branch.Id,
                CustomEmployeeCode = null, // Auto-generate!
                InvitedById = DefaultUserId,
                ExpiresAt = DateTime.UtcNow.AddDays(7),
                Status = InvitationStatus.Pending,
                Token = "tok_autogen"
            };
            await OnboardingTestData.CompleteAsync(db, invitation);
            db.Invitations.Add(invitation);
            await db.SaveChangesAsync();

            invitationId = invitation.Id;
            branchId = branch.Id;
        });

        clerkMock
            .Setup(c => c.Users.UpdateMetadataAsync(
                targetClerkId,
                It.IsAny<UpdateUserMetadataRequestBody>(),
                It.IsAny<RetryConfig>()))
            .ReturnsAsync(new UpdateUserMetadataResponse());

        var payload = new ClerkWebhookEvent
        {
            Type = "user.created",
            Object = "event",
            Data = new()
            {
                Id = targetClerkId,
                FirstName = "Auto",
                LastName = "Generated",
                PrimaryEmailAddressId = "em_a",
                EmailAddresses =
                [
                    new()
                    {
                        Id = "em_a", EmailAddress = "autogen@seyal.com", Verification = new() { Status = "verified" }
                    }
                ],
                PublicMetadata = new()
                {
                    { "seyal_invitation_id", invitationId.ToString() }
                }
            }
        };

        var client = CreateClient();

        var response = await client.PostAsJsonAsync(WebhookRoute, payload);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.ClerkId == targetClerkId);
            var employee = await db.Employees.Include(e => e.Assignments).IgnoreQueryFilters()
                                   .FirstAsync(e => e.UserId == user.Id);

            employee.BranchId.ShouldBe(branchId);
            employee.EmployeeCode.ShouldBe("AUT-0001");
        });
    }
}