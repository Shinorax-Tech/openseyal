using System.Net;
using System.Text.Json;
using FastEndpoints;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Invitations;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Invitations;

public class GetInvitationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetInvitation_ExistingInvitation_ReturnsOkAndData()
    {
        var invitationId = Guid.Empty;
        var email = $"getinv_{Guid.NewGuid():N}@test.com";

        var branchId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var role = new Role { OrganizationId = DefaultOrganizationId, Name = $"GetInvRole_{Guid.NewGuid():N}" };
            var branch = new Branch
            {
                OrganizationId = DefaultOrganizationId, Name = "GetInv Branch", Code = $"GIB-{Guid.NewGuid():N}"[..10]
            };
            db.Roles.Add(role);
            db.Branches.Add(branch);

            var invitation = new Invitation
            {
                OrganizationId = DefaultOrganizationId,
                Email = email,
                RoleAssignments = [new() { OrganizationId = DefaultOrganizationId, RoleId = role.Id }],
                BranchId = branch.Id,
                CustomEmployeeCode = "CUSTOM-INV-01",
                InvitedById = DefaultUserId,
                ExpiresAt = DateTime.UtcNow.AddDays(7),
                Status = InvitationStatus.Pending,
                Token = "clerk_token_get"
            };
            await OnboardingTestData.CompleteAsync(db, invitation);
            db.Invitations.Add(invitation);
            await db.SaveChangesAsync();

            invitationId = invitation.Id;
            branchId = branch.Id;
        });

        var req = new GetInvitationRequest { Id = invitationId };
        var client = CreateClient();

        var (rsp, res) = await client.GETAsync<GetInvitationEndpoint, GetInvitationRequest, InvitationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(invitationId);
        res.Email.ShouldBe(email);
        res.BranchId.ShouldBe(branchId);
        res.CustomEmployeeCode.ShouldBe("CUSTOM-INV-01");
        res.Status.ShouldBe(InvitationStatus.Pending);
        res.InvitedById.ShouldBe(DefaultUserId);
    }

    [Fact]
    public async Task GetInvitation_NonExistentId_ReturnsNotFound()
    {
        var req = new GetInvitationRequest { Id = Guid.NewGuid() };
        var client = CreateClient();

        var (rsp, _) = await client.GETAsync<GetInvitationEndpoint, GetInvitationRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetInvitation_OutsideBranchScope_ReturnsNotFound()
    {
        var invitationId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var otherBranch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Other", Code = "OTHER" };
            db.Branches.Add(otherBranch);
            await db.SaveChangesAsync();

            var otherInvite = new Invitation
            {
                OrganizationId = DefaultOrganizationId,
                Email = "secret_inv@test.com",
                BranchId = otherBranch.Id,
                InvitedById = DefaultUserId,
                Status = InvitationStatus.Pending,
                Token = "other_token"
            };
            await OnboardingTestData.CompleteAsync(db, otherInvite);
            db.Invitations.Add(otherInvite);
            await db.SaveChangesAsync();

            invitationId = otherInvite.Id;
        });

        var req = new GetInvitationRequest { Id = invitationId };
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.EmployeesRead);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[] { new PermissionScopeClaim(AppPermissions.EmployeesRead, false, [DefaultBranchId]) }));
        });

        var (rsp, _) = await client.GETAsync<GetInvitationEndpoint, GetInvitationRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}