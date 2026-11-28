using System.Net;
using System.Text.Json;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Invitations;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Invitations;

public class GetInvitationsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetInvitations_PaginationAndProjection_Succeeds()
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var roleName = string.Empty;

        var branchId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var role = new Role { OrganizationId = DefaultOrganizationId, Name = $"GetInvRole_{Guid.NewGuid():N}" };
            var branch = new Branch
            {
                OrganizationId = DefaultOrganizationId, Name = "GetInvs Branch", Code = $"GIS-{Guid.NewGuid():N}"[..10]
            };
            db.Roles.Add(role);
            db.Branches.Add(branch);

            var pending1 = new Invitation
            {
                OrganizationId = DefaultOrganizationId, Email = $"p1_{suffix}@test.com",
                RoleAssignments = [new() { OrganizationId = DefaultOrganizationId, RoleId = role.Id }],
                BranchId = branch.Id,
                CustomEmployeeCode = "CUST-P1",
                InvitedById = DefaultUserId,
                Status = InvitationStatus.Pending, Token = "t1"
            };
            var pending2 = new Invitation
            {
                OrganizationId = DefaultOrganizationId, Email = $"p2_{suffix}@test.com",
                RoleAssignments = [new() { OrganizationId = DefaultOrganizationId, RoleId = role.Id }],
                InvitedById = DefaultUserId,
                Status = InvitationStatus.Pending, Token = "t2"
            };
            var accepted = new Invitation
            {
                OrganizationId = DefaultOrganizationId, Email = $"a1_{suffix}@test.com",
                RoleAssignments = [new() { OrganizationId = DefaultOrganizationId, RoleId = role.Id }],
                InvitedById = DefaultUserId,
                Status = InvitationStatus.Accepted, Token = "t3"
            };
            await OnboardingTestData.CompleteAsync(db, pending1);
            await OnboardingTestData.CompleteAsync(db, pending2);
            await OnboardingTestData.CompleteAsync(db, accepted);
            await db.Invitations.AddRangeAsync(pending1, pending2, accepted);
            await db.SaveChangesAsync();
            roleName = role.Name;
            branchId = branch.Id;
        });

        var client = CreateClient();

        var request = new GetInvitationsRequest { Filter = "Status=Pending" };

        var (rsp, res) =
            await client.GETAsync<GetInvitationsEndpoint, GetInvitationsRequest, Paging<InvitationResponse>>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBeGreaterThanOrEqualTo(2);

        var returnedInvites = res.Data.Where(i => i.Email.Contains(suffix)).ToList();
        returnedInvites.Count.ShouldBe(2);

        var invite1 = returnedInvites.First(i => i.Email.StartsWith("p1_"));
        invite1.RoleAssignments.Single().RoleName.ShouldBe(roleName);
        invite1.InvitedByName.ShouldNotBeNullOrEmpty();
        invite1.Status.ShouldBe(InvitationStatus.Pending);
        invite1.BranchId.ShouldBe(branchId);
        invite1.CustomEmployeeCode.ShouldBe("CUST-P1");
    }

    [Fact]
    public async Task GetInvitations_BranchScope_ExcludesInaccessibleInvitations()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var otherBranch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Other", Code = "OTHER" };
            db.Branches.Add(otherBranch);
            await db.SaveChangesAsync();

            var otherInvite = new Invitation
            {
                OrganizationId = DefaultOrganizationId,
                Email = "other_invite@test.com",
                BranchId = otherBranch.Id,
                InvitedById = DefaultUserId,
                Status = InvitationStatus.Pending,
                Token = "other_t"
            };
            await OnboardingTestData.CompleteAsync(db, otherInvite);
            db.Invitations.Add(otherInvite);
            await db.SaveChangesAsync();
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.EmployeesRead);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[] { new PermissionScopeClaim(AppPermissions.EmployeesRead, false, [DefaultBranchId]) }));
        });
        var request = new GetInvitationsRequest { Filter = "Email=other_invite@test.com" };

        var (rsp, res) =
            await client.GETAsync<GetInvitationsEndpoint, GetInvitationsRequest, Paging<InvitationResponse>>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.ShouldBeEmpty();
    }
}