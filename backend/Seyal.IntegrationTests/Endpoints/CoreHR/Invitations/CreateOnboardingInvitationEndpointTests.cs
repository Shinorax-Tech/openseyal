using System.Net;
using System.Text.Json;
using Clerk.BackendAPI.Models.Operations;
using Clerk.BackendAPI.Utils.Retries;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Moq;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Invitations;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Invitations;

public class CreateOnboardingInvitationEndpointTests(SeyalAppFixture app) : OnboardingTestBase(app)
{
    [Theory, InlineData(false), InlineData(true)]
    public async Task CancelledInvitation_ReconcilesProviderBeforeCreating(bool cleanupFails)
    {
        var req = await RequestAsync();
        var cancelled = new CreateOnboardingInvitationMapper().ToEntity(
            req,
            DefaultOrganizationId,
            DefaultUserId,
            new(2026, 11, 20, 0, 0, 0, DateTimeKind.Utc));
        cancelled.Status = InvitationStatus.Cancelled;
        cancelled.Token = $"orphaned_{TestExecutionId}";
        await ExecuteDbContextAsync(async db =>
        {
            db.Invitations.Add(cancelled);
            await db.SaveChangesAsync();
        });
        var pendingAtProvider = true;
        ClerkMock.Setup(c => c.Invitations.RevokeAsync(cancelled.Token, It.IsAny<RetryConfig>()))
                 .Returns(() =>
                 {
                     if (cleanupFails)
                         throw new HttpRequestException("provider unavailable");

                     pendingAtProvider = false;

                     return Task.FromResult(new RevokeInvitationResponse());
                 });
        ClerkMock.Setup(c => c.Invitations.CreateAsync(
                     It.IsAny<CreateInvitationRequestBody>(),
                     It.IsAny<RetryConfig>()))
                 .Returns(() =>
                 {
                     pendingAtProvider.ShouldBeFalse();

                     return Task.FromResult(
                         new CreateInvitationResponse
                             { Invitation = new() { Id = $"replacement_{TestExecutionId}" } });
                 });

        var (response, _) = await CreateIdempotentClient()
                                .POSTAsync<CreateOnboardingInvitationEndpoint, CreateOnboardingInvitationRequest,
                                    EmptyResponse>(req);

        response.StatusCode.ShouldBe(cleanupFails ? HttpStatusCode.BadGateway : HttpStatusCode.Created);
        ClerkMock.Verify(c => c.Invitations.RevokeAsync(cancelled.Token, It.IsAny<RetryConfig>()), Times.Once);
        ClerkMock.Verify(
            c => c.Invitations.CreateAsync(It.IsAny<CreateInvitationRequestBody>(), It.IsAny<RetryConfig>()),
            cleanupFails ? Times.Never() : Times.Once());
        var rows = await ExecuteDbContextAsync(db => db.Invitations.AsNoTracking().ToListAsync());
        rows.Count.ShouldBe(cleanupFails ? 1 : 2);
        rows.Single(i => i.Id == cancelled.Id).Status.ShouldBe(InvitationStatus.Cancelled);
    }

    [Fact]
    public async Task CompleteProfile_PersistsMultipleScopedRolesAndSupervisors()
    {
        var req = await RequestAsync();
        req.CustomEmployeeCode = "EMP-042";
        req.RoleAssignments.Add(
            new(req.RoleAssignments.Single().RoleId, DefaultBranchId, req.InitialAssignment.DepartmentId));
        MockInvitation();
        var (response, result) = await CreateIdempotentClient()
                                     .POSTAsync<CreateOnboardingInvitationEndpoint, CreateOnboardingInvitationRequest,
                                         InvitationResponse>(req);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        result.FirstName.ShouldBe("Jane");
        result.InitialAssignment.ShouldBe(req.InitialAssignment);
        result.RoleAssignments.Count.ShouldBe(2);
        result.Supervisors.ShouldBe(req.Supervisors);
        response.Headers.Location.ShouldNotBeNull();
        var stored = await ExecuteDbContextAsync(db => db.Invitations.AsNoTracking()
                                                         .Include(i => i.RoleAssignments).Include(i => i.Supervisors)
                                                         .SingleAsync(i => i.Id == result.Id));
        stored.DepartmentId.ShouldBe(req.InitialAssignment.DepartmentId);
        stored.RoleAssignments.Count.ShouldBe(2);
        stored.Supervisors.Single().SupervisorId.ShouldBe(DefaultEmployeeId);
        ClerkMock.Verify(
            c => c.Invitations.CreateAsync(It.IsAny<CreateInvitationRequestBody>(), It.IsAny<RetryConfig>()),
            Times.Once);
    }

    [Fact]
    public async Task EmployeesManageAlone_CanDelegateEligibleRole()
    {
        var req = await RequestAsync();
        MockInvitation();
        var client = CreateIdempotentClient();
        client.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.EmployeesManage);
        var (response, _) =
            await client
                .POSTAsync<CreateOnboardingInvitationEndpoint, CreateOnboardingInvitationRequest, InvitationResponse>(
                    req);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        ClerkMock.Verify(
            c => c.Invitations.CreateAsync(It.IsAny<CreateInvitationRequestBody>(), It.IsAny<RetryConfig>()),
            Times.Once);
    }

    [Theory, InlineData("global"), InlineData("reports"), InlineData("permission"), InlineData("admin")]
    public async Task EmployeesManageAlone_CannotEscalate(string kind)
    {
        var req = await RequestAsync();
        var roleId = req.RoleAssignments.Single().RoleId;

        if (kind == "permission")
        {
            await ExecuteDbContextAsync(async db =>
            {
                db.RolePermissions.Add(new() { RoleId = roleId, PermissionName = AppPermissions.PayrollRead });
                await db.SaveChangesAsync();
            });
        }

        if (kind == "admin")
        {
            roleId = await ExecuteDbContextAsync(db
                         => db.Roles.Where(r => r.Name == AppRoles.Admin).Select(r => r.Id).SingleAsync());
        }
        req.RoleAssignments =
            [new(roleId, kind is "global" or "reports" or "admin" ? null : DefaultBranchId, null, kind == "reports")];
        var client = CreateIdempotentClient();
        client.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.EmployeesManage);
        var (response, _) =
            await client
                .POSTAsync<CreateOnboardingInvitationEndpoint, CreateOnboardingInvitationRequest, EmptyResponse>(req);
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        VerifyNoInvitation();
    }

    [Theory, InlineData("department"), InlineData("designation"), InlineData("shift"), InlineData("week"),
     InlineData("supervisor")]
    public async Task InvalidConfiguration_IsRejectedBeforeClerk(string field)
    {
        var req = await RequestAsync();
        req.InitialAssignment = field switch
        {
            "department" => req.InitialAssignment with { DepartmentId = Guid.NewGuid() },
            "designation" => req.InitialAssignment with { DesignationId = Guid.NewGuid() },
            "shift" => req.InitialAssignment with { ShiftId = Guid.NewGuid() },
            "week" => req.InitialAssignment with { WorkWeekProfileId = Guid.NewGuid() },
            _ => req.InitialAssignment
        };
        if (field == "supervisor")
            req.Supervisors = [new(Guid.NewGuid(), SupervisorType.Primary)];
        var (response, _) = await CreateIdempotentClient()
                                .POSTAsync<CreateOnboardingInvitationEndpoint, CreateOnboardingInvitationRequest,
                                    EmptyResponse>(req);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        VerifyNoInvitation();
    }

    [Fact]
    public async Task ClerkFailure_CreatesNoInvitation()
    {
        var req = await RequestAsync();
        ClerkMock
            .Setup(c => c.Invitations.CreateAsync(It.IsAny<CreateInvitationRequestBody>(), It.IsAny<RetryConfig>()))
            .ThrowsAsync(new("provider unavailable"));
        var (response, _) = await CreateIdempotentClient()
                                .POSTAsync<CreateOnboardingInvitationEndpoint, CreateOnboardingInvitationRequest,
                                    EmptyResponse>(req);
        response.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        (await ExecuteDbContextAsync(db => db.Invitations.AsNoTracking().CountAsync())).ShouldBe(0);
        ClerkMock.Verify(
            c => c.Invitations.CreateAsync(It.IsAny<CreateInvitationRequestBody>(), It.IsAny<RetryConfig>()),
            Times.Once);
    }

    [Fact]
    public async Task DepartmentDelegate_CannotGrantBranchWideRole()
    {
        var req = await RequestAsync();
        req.Supervisors = [];
        var client = CreateIdempotentClient();
        client.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.EmployeesManage);
        client.DefaultRequestHeaders.Add(
            "X-Test-PermissionScopes",
            JsonSerializer.Serialize(
                new[]
                {
                    new PermissionScopeClaim(
                        AppPermissions.EmployeesManage,
                        false,
                        [],
                        [req.InitialAssignment.DepartmentId])
                }));
        var (response, _) =
            await client
                .POSTAsync<CreateOnboardingInvitationEndpoint, CreateOnboardingInvitationRequest, EmptyResponse>(req);
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        VerifyNoInvitation();
        req.RoleAssignments =
            [new(req.RoleAssignments.Single().RoleId, DefaultBranchId, req.InitialAssignment.DepartmentId)];
        MockInvitation();
        client.DefaultRequestHeaders.Remove("Idempotency-Key");
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        var (created, _) =
            await client
                .POSTAsync<CreateOnboardingInvitationEndpoint, CreateOnboardingInvitationRequest, InvitationResponse>(
                    req);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        ClerkMock.Verify(
            c => c.Invitations.CreateAsync(It.IsAny<CreateInvitationRequestBody>(), It.IsAny<RetryConfig>()),
            Times.Once);
    }

    [Fact]
    public async Task CustomCode_IsReservedAcrossPendingInvitations()
    {
        var req = await RequestAsync();
        req.CustomEmployeeCode = "EMP-042";
        MockInvitation();
        var (created, _) = await CreateIdempotentClient()
                               .POSTAsync<CreateOnboardingInvitationEndpoint, CreateOnboardingInvitationRequest,
                                   InvitationResponse>(req);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        req.Email = "other_" + req.Email;
        req.CustomEmployeeCode = "emp-042";
        var (conflict, _) = await CreateIdempotentClient()
                                .POSTAsync<CreateOnboardingInvitationEndpoint, CreateOnboardingInvitationRequest,
                                    EmptyResponse>(req);
        conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        ClerkMock.Verify(
            c => c.Invitations.CreateAsync(It.IsAny<CreateInvitationRequestBody>(), It.IsAny<RetryConfig>()),
            Times.Once);
    }
}