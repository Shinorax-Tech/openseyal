using Clerk.BackendAPI;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.CoreHR.Invitations;
using Seyal.Features.CoreHR.PreOnboarding;

namespace Seyal.Infrastructure.Authentication;

public enum IdentityBootstrapStatus
{
    Ready,
    InvitationUnavailable,
    WorkspaceUnprovisioned
}

public record IdentityBootstrapResponse(IdentityBootstrapStatus Status,
                                        Guid? UserId,
                                        Guid? OrganizationId,
                                        Guid? EmployeeId);

// Both trusted Clerk webhooks and authenticated bootstrap use an isolated system context.
public class ClerkUserProvisioningService(DbContextOptions<AppDbContext> dbOptions,
                                          IClerkBackendApi clerkClient,
                                          TimeProvider timeProvider,
                                          IUserContextService userContextService,
                                          IPermissionCacheService permissionCache)
{
    public async Task<IdentityBootstrapResponse> ProvisionAsync(ClerkWebhookData data, CancellationToken ct)
    {
        var primaryEmail = data.EmailAddresses.FirstOrDefault(e => e.Id == data.PrimaryEmailAddressId);

        if (primaryEmail == null || string.IsNullOrWhiteSpace(primaryEmail.EmailAddress))
            return new(IdentityBootstrapStatus.InvitationUnavailable, null, null, null);

        var email = primaryEmail.EmailAddress.Trim();
        await using var dbContext = new AppDbContext(dbOptions, timeProvider: timeProvider);
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);

        // Serialize creation even before a User row exists. Normalize email for account linking.
        await dbContext.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({"clerk:" + data.Id}, 0))",
            ct);
        await dbContext.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({"clerk-email:" + email.ToUpperInvariant()}, 0))",
            ct);

        var organizationId = await dbContext.Organizations.Select(o => (Guid?)o.Id).SingleOrDefaultAsync(ct);

        if (organizationId is not { } workspaceId)
            return new(IdentityBootstrapStatus.WorkspaceUnprovisioned, null, null, null);

        dbContext.CurrentOrganizationId = workspaceId;
        var user = await dbContext.Users.IgnoreQueryFilters().SingleOrDefaultAsync(u => u.ClerkId == data.Id, ct);

        if (user?.DeletedAt != null ||
            await dbContext.Users.AnyAsync(u => u.ClerkId != data.Id && u.Email.ToUpper() == email.ToUpper(), ct))
            return new(IdentityBootstrapStatus.InvitationUnavailable, null, null, null);

        Guid? employeeId;
        var joined = user == null;

        if (user == null)
        {
            if (data.PublicMetadata?.TryGetValue("seyal_invitation_id", out var invitationValue) != true ||
                !Guid.TryParse(invitationValue?.ToString(), out var invitationId))
                return new(IdentityBootstrapStatus.InvitationUnavailable, null, null, null);

            var invitation = await dbContext.Invitations
                                            .FromSql(
                                                $"""SELECT *, xmin FROM "Invitations" WHERE "Id" = {invitationId} AND "OrganizationId" = {workspaceId} FOR UPDATE""")
                                            .SingleOrDefaultAsync(ct);

            if (invitation is not { Status: InvitationStatus.Pending } ||
                invitation.ExpiresAt <= timeProvider.GetUtcNow().UtcDateTime ||
                string.IsNullOrWhiteSpace(invitation.FirstName) ||
                string.IsNullOrWhiteSpace(invitation.LastName) ||
                !data.EmailAddresses.Any(e => e.Verification?.Status == "verified" &&
                                              string.Equals(
                                                  e.EmailAddress.Trim(),
                                                  invitation.Email.Trim(),
                                                  StringComparison.OrdinalIgnoreCase)))
                return new(IdentityBootstrapStatus.InvitationUnavailable, null, null, null);

            await dbContext.Entry(invitation).Collection(i => i.RoleAssignments).LoadAsync(ct);
            await dbContext.Entry(invitation).Collection(i => i.Supervisors).LoadAsync(ct);

            try
            {
                await OnboardingValidation.ValidateAsync(dbContext, invitation, null, ct);
            }
            catch (ApiException)
            {
                return new(IdentityBootstrapStatus.InvitationUnavailable, null, null, null);
            }

            if (!await CandidateAcceptance.ValidAsync(dbContext, invitation, ct))
                return new(IdentityBootstrapStatus.InvitationUnavailable, null, null, null);

            user = new() { ClerkId = data.Id, Email = email, OrganizationId = workspaceId };
            dbContext.Users.Add(user);
            employeeId = await AcceptAsync(dbContext, user, invitation, ct);
        }
        else
        {
            employeeId = await dbContext.Employees.Where(e => e.UserId == user.Id && e.OrganizationId == workspaceId)
                                        .Select(e => (Guid?)e.Id).SingleOrDefaultAsync(ct);

            if (employeeId == null)
                return new(IdentityBootstrapStatus.InvitationUnavailable, null, null, null);

            user.Email = email;
        }

        await dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        await userContextService.InvalidateUserContextAsync(data.Id, ct);

        if (joined)
        {
            await permissionCache.InvalidateUserPermissionsAsync(workspaceId, user.Id, ct);

            try
            {
                await clerkClient.Users.UpdateMetadataAsync(
                    data.Id,
                    new()
                    {
                        PublicMetadata = new()
                        {
                            { "seyal_user_id", user.Id.ToString() },
                            { "organization_id", workspaceId.ToString() },
                            { "employee_id", employeeId.Value.ToString() }
                        }
                    });
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Database membership is authoritative even when provider metadata sync fails.
            }
        }

        return new(IdentityBootstrapStatus.Ready, user.Id, workspaceId, employeeId);
    }

    private async Task<Guid> AcceptAsync(AppDbContext dbContext, User user, Invitation invitation, CancellationToken ct)
    {
        var employeeCodeGenerator = new EmployeeCodeGeneratorService(dbContext, timeProvider);
        var leavePolicies = new LeavePolicySyncService(
            dbContext,
            new EmployeeAssignmentService(dbContext, timeProvider),
            timeProvider);
        invitation.Status = InvitationStatus.Accepted;
        invitation.AcceptedAt = timeProvider.GetUtcNow().UtcDateTime;
        user.FirstName = invitation.FirstName;
        user.LastName = invitation.LastName;
        var assignedEmployeeCode = invitation.CustomEmployeeCode ??
                                   await employeeCodeGenerator.GenerateNextCodeAsync(
                                       invitation.OrganizationId,
                                       invitation.BranchId!.Value,
                                       invitation.JoinedAt!.Value,
                                       ct);

        var employee = new Employee
        {
            UserId = user.Id,
            OrganizationId = invitation.OrganizationId,
            EmployeeCode = assignedEmployeeCode,
            Status = EmployeeStatus.Active,
            JoinedAt = invitation.JoinedAt!.Value,
            DateOfBirth = null,
            AssignmentInstant = timeProvider.GetUtcNow(),
            Assignments =
            [
                new()
                {
                    OrganizationId = invitation.OrganizationId,
                    EffectiveFrom = invitation.JoinedAt.Value,
                    BranchId = invitation.BranchId!.Value,
                    DepartmentId = invitation.DepartmentId,
                    DesignationId = invitation.DesignationId,
                    ShiftId = invitation.ShiftId,
                    WorkWeekProfileId = invitation.WorkWeekProfileId
                }
            ]
        };
        dbContext.Employees.Add(employee);
        await leavePolicies.AllocateOnboardingLeavesAsync(employee, ct);

        foreach (var role in invitation.RoleAssignments)
        {
            dbContext.UserRoles.Add(
                new()
                {
                    UserId = user.Id, OrganizationId = invitation.OrganizationId, RoleId = role.RoleId,
                    BranchId = role.BranchId, DepartmentId = role.DepartmentId,
                    DirectReportsOnly = role.DirectReportsOnly
                });
        }

        foreach (var supervisor in invitation.Supervisors)
        {
            employee.Supervisors.Add(
                new()
                {
                    OrganizationId = invitation.OrganizationId, EmployeeId = employee.Id,
                    SupervisorId = supervisor.SupervisorId, Type = supervisor.Type
                });
        }

        await CandidateAcceptance.ApplyAsync(dbContext, employee, invitation, ct);

        return employee.Id;
    }
}