using System.Text.Json;
using Clerk.BackendAPI;
using Clerk.BackendAPI.Models.Operations;
using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Employees;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;
using Mode = FastEndpoints.Mode;

namespace Seyal.Features.CoreHR.Invitations;

public class CreateOnboardingInvitationRequest
{
    public string Email { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public InitialAssignmentInput InitialAssignment { get; set; } = null!;
    public List<RoleAssignmentInput> RoleAssignments { get; set; } = [];
    public List<OnboardingSupervisorInput> Supervisors { get; set; } = [];
    public string? CustomEmployeeCode { get; set; }
    public DateOnly JoinedAt { get; set; }
}

public class CreateOnboardingInvitationValidator : Validator<CreateOnboardingInvitationRequest>
{
    public CreateOnboardingInvitationValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("A valid email address is required.");

        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(200);

        RuleFor(x => x.InitialAssignment).NotNull();
        RuleFor(x => x.RoleAssignments).NotEmpty();
        RuleForEach(x => x.RoleAssignments).NotNull();
        RuleFor(x => x.Supervisors).NotNull();
        RuleForEach(x => x.Supervisors).NotNull();
        RuleFor(x => x.JoinedAt).NotEmpty();

        RuleFor(x => x.CustomEmployeeCode)
            .MaximumLength(64).WithMessage("CustomEmployeeCode cannot exceed 64 characters.");
    }
}

public class CreateOnboardingInvitationEndpoint(AppDbContext dbContext,
                                                ICurrentUserService currentUser,
                                                IClerkBackendApi clerkClient,
                                                ILogger<CreateOnboardingInvitationEndpoint> logger,
                                                TimeProvider timeProvider)
    : Endpoint<CreateOnboardingInvitationRequest, InvitationResponse, CreateOnboardingInvitationMapper>
{
    public override void Configure()
    {
        Post("onboarding/invitations");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(CreateOnboardingInvitationRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var invitation = Map.ToEntity(
            req,
            organizationId,
            currentUser.UserId!.Value,
            timeProvider.GetUtcNow().UtcDateTime.AddDays(7));
        await OnboardingValidation.ValidateAsync(dbContext, invitation, currentUser, ct);
        var targetUserExists = await dbContext.Users
                                              .AnyAsync(
                                                  u => u.Email.ToUpper() == req.Email.Trim().ToUpper(),
                                                  ct);

        if (targetUserExists)
            throw new ApiException(400, "An account already exists for this email.");

        // Prevent duplicate active invites for the same email
        var existingInvite = await dbContext.Invitations
                                            .AnyAsync(
                                                i => i.Email.ToUpper() == req.Email.Trim().ToUpper() &&
                                                     i.Status == InvitationStatus.Pending,
                                                ct);

        if (existingInvite)
            throw new ApiException(400, "An active invitation already exists for this email.");

        // Older revocations could cancel SQL state while leaving Clerk's invitation pending.
        // Only reconcile tokens belonging to this organization and the requested email.
        var cancelledTokens = await dbContext.Invitations.AsNoTracking()
                                             .Where(i => i.Email.ToUpper() ==
                                                         invitation.Email.ToUpper() &&
                                                         i.Status == InvitationStatus.Cancelled)
                                             .Select(i => i.Token).Distinct().ToListAsync(ct);
        foreach (var token in cancelledTokens)
            await InvitationProvider.RevokeAsync(clerkClient, token);

        var invitationId = Guid.CreateVersion7();

        // Call Clerk API FIRST so we don't save an orphaned DB record if Clerk fails
        var clerkRequest = new CreateInvitationRequestBody
        {
            EmailAddress = invitation.Email,
            PublicMetadata = new()
            {
                { "seyal_invitation_id", invitationId.ToString() }
            }
        };

        CreateInvitationResponse clerkResponse;

        try
        {
            clerkResponse = await clerkClient.Invitations.CreateAsync(clerkRequest);
        }
        catch (Exception ex)
        {
            var clerkError = ex.ToString();
            var errorPayload = ex.GetType().GetProperty("Payload")?.GetValue(ex);
            if (errorPayload is not null)
                clerkError += JsonSerializer.Serialize(errorPayload);

            logger.LogError(ex, "Clerk invitation creation failed for {Email}", req.Email);

            if (clerkError.Contains("already exists", StringComparison.OrdinalIgnoreCase) ||
                clerkError.Contains("already been taken", StringComparison.OrdinalIgnoreCase) ||
                clerkError.Contains("email_address_exists", StringComparison.OrdinalIgnoreCase) ||
                clerkError.Contains("form_identifier_exists", StringComparison.OrdinalIgnoreCase) ||
                clerkError.Contains("user_exists", StringComparison.OrdinalIgnoreCase) ||
                clerkError.Contains("duplicate invitation", StringComparison.OrdinalIgnoreCase))
            {
                throw new ApiException(
                    409,
                    "The identity provider reports an existing account or pending invitation for this email. Check both Users and Invitations in Clerk; revoking an invitation does not remove an existing account.");
            }

            throw new ApiException(502, "Failed to issue invitation with identity provider. Please try again.");
        }

        invitation.Id = invitationId;
        invitation.Token = clerkResponse.Invitation!.Id;

        dbContext.Invitations.Add(invitation);
        await dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        await new EmployeeInvitedEvent
        {
            OrganizationId = invitation.OrganizationId,
            BranchId = invitation.BranchId ?? Guid.Empty,
            Email = invitation.Email,
            RoleIds = invitation.RoleAssignments.Select(r => r.RoleId).ToList(),
            InvitedById = invitation.InvitedById,
            EmployeeCode = invitation.CustomEmployeeCode
        }.PublishAsync(Mode.WaitForNone, CancellationToken.None);

        var response = await dbContext.Invitations.AsNoTracking()
                                      .Where(i => i.Id == invitation.Id)
                                      .Select(InvitationProjection.Response)
                                      .FirstAsync(ct);

        await Send.CreatedAtAsync<GetInvitationEndpoint>(new { id = response.Id }, response, cancellation: ct);
    }
}

public sealed class
    CreateOnboardingInvitationMapper : Mapper<CreateOnboardingInvitationRequest, InvitationResponse, Invitation>
{
    public Invitation ToEntity(CreateOnboardingInvitationRequest r,
                               Guid organizationId,
                               Guid invitedById,
                               DateTime expiresAt)
        => new()
        {
            Email = r.Email.Trim(),
            FirstName = r.FirstName.Trim(),
            LastName = r.LastName.Trim(),
            OrganizationId = organizationId,
            BranchId = r.InitialAssignment.BranchId,
            DepartmentId = r.InitialAssignment.DepartmentId,
            DesignationId = r.InitialAssignment.DesignationId,
            ShiftId = r.InitialAssignment.ShiftId,
            WorkWeekProfileId = r.InitialAssignment.WorkWeekProfileId,
            RoleAssignments = r.RoleAssignments.Select(g => new InvitationRole
            {
                OrganizationId = organizationId, RoleId = g.RoleId, BranchId = g.BranchId,
                DepartmentId = g.DepartmentId, DirectReportsOnly = g.DirectReportsOnly
            }).ToList(),
            Supervisors = r.Supervisors.Select(g => new InvitationSupervisor
            {
                OrganizationId = organizationId, SupervisorId = g.SupervisorId, Type = g.Type
            }).ToList(),
            JoinedAt = r.JoinedAt,
            CustomEmployeeCode = string.IsNullOrWhiteSpace(r.CustomEmployeeCode) ? null : r.CustomEmployeeCode.Trim(),
            InvitedById = invitedById,
            ExpiresAt = expiresAt,
            Status = InvitationStatus.Pending,
            Token = "pending"
        };
}