using Clerk.BackendAPI;
using Clerk.BackendAPI.Models.Operations;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.PreOnboarding;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;
using Mode = FastEndpoints.Mode;

namespace Seyal.Features.CoreHR.Invitations;

public class ResendInvitationRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class ResendInvitationEndpoint(AppDbContext dbContext,
                                      IClerkBackendApi clerkClient,
                                      ICurrentUserService currentUser,
                                      TimeProvider timeProvider)
    : Endpoint<ResendInvitationRequest, InvitationResponse, ResendInvitationMapper>
{
    public override void Configure()
    {
        Post("onboarding/invitations/{id}/resend");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(ResendInvitationRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        await dbContext.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM \"Invitations\" WHERE \"Id\" = {req.Id} AND \"OrganizationId\" = {currentUser.OrganizationId.Value} FOR UPDATE",
            ct);
        var oldInvitation = await dbContext.Invitations.Include(i => i.RoleAssignments).Include(i => i.Supervisors)
                                           .AuthorizeScope(
                                               currentUser,
                                               AppPermissions.EmployeesManage).FirstOrDefaultAsync(
                                               i => i.Id == req.Id,
                                               ct);

        if (oldInvitation == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(oldInvitation, req.IfMatch);

        if (CandidateAcceptance.IsPendingDispatch(oldInvitation.Token) &&
            oldInvitation.Status == InvitationStatus.Pending)
        {
            throw new ApiException(
                409,
                "The candidate invitation is still being dispatched. Inspect its conversion status.");
        }

        await OnboardingValidation.ValidateAsync(dbContext, oldInvitation, currentUser, ct);

        if (oldInvitation.Status is InvitationStatus.Accepted or InvitationStatus.Rejected)
            throw new ApiException(400, $"Cannot resend an invitation that is {oldInvitation.Status}.");

        // Retry cleanup even for locally cancelled rows created before provider failures were surfaced.
        await InvitationProvider.RevokeAsync(clerkClient, oldInvitation.Token);

        var newInvitationId = Guid.CreateVersion7();

        // Generate new invite via Clerk FIRST
        var clerkRequest = new CreateInvitationRequestBody
        {
            EmailAddress = oldInvitation.Email,
            PublicMetadata = new()
            {
                { "seyal_invitation_id", newInvitationId.ToString() }
            }
        };

        CreateInvitationResponse clerkResponse;

        try
        {
            clerkResponse = await clerkClient.Invitations.CreateAsync(clerkRequest);
        }
        catch (Exception)
        {
            throw new ApiException(502, "Failed to resend invitation with identity provider. Please try again.");
        }

        // Mark old as canceled
        oldInvitation.Status = InvitationStatus.Cancelled;
        oldInvitation.RevokedAt = timeProvider.GetUtcNow().UtcDateTime;

        // Create a fresh local invitation record
        var newInvitation = Map.ToNewInvitation(
            oldInvitation,
            currentUser.OrganizationId!.Value,
            currentUser.UserId!.Value,
            timeProvider.GetUtcNow().UtcDateTime.AddDays(7));

        newInvitation.Id = newInvitationId;
        newInvitation.Token = clerkResponse.Invitation!.Id;

        var candidate =
            await dbContext.CandidateOnboardings.SingleOrDefaultAsync(c => c.InvitationId == oldInvitation.Id, ct);

        if (candidate != null)
        {
            candidate.InvitationId = newInvitation.Id;
            candidate.Status = CandidateStatus.Onboarded;
            candidate.ConversionStatus = ConversionStatus.Completed;
            candidate.OnboardedAt ??= timeProvider.GetUtcNow().UtcDateTime;
            candidate.MagicTokenHash = null;
            candidate.TokenExpiresAt = null;
        }
        dbContext.Invitations.Add(newInvitation);
        await dbContext.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);

        await new EmployeeInvitedEvent
        {
            OrganizationId = newInvitation.OrganizationId,
            BranchId = newInvitation.BranchId ?? Guid.Empty,
            Email = newInvitation.Email,
            RoleIds = newInvitation.RoleAssignments.Select(r => r.RoleId).ToList(),
            InvitedById = newInvitation.InvitedById,
            EmployeeCode = newInvitation.CustomEmployeeCode
        }.PublishAsync(Mode.WaitForNone, CancellationToken.None);

        var response = await dbContext.Invitations.AsNoTracking()
                                      .Where(i => i.Id == newInvitation.Id)
                                      .Select(InvitationProjection.Response)
                                      .FirstAsync(ct);

        await Send.OkAsync(response, ct);
    }
}

public sealed class ResendInvitationMapper : Mapper<ResendInvitationRequest, InvitationResponse, Invitation>
{
    public Invitation ToNewInvitation(Invitation oldInvitation,
                                      Guid organizationId,
                                      Guid invitedById,
                                      DateTime expiresAt)
        => new()
        {
            Email = oldInvitation.Email,
            FirstName = oldInvitation.FirstName,
            LastName = oldInvitation.LastName,
            OrganizationId = organizationId,
            DepartmentId = oldInvitation.DepartmentId,
            DesignationId = oldInvitation.DesignationId,
            ShiftId = oldInvitation.ShiftId,
            WorkWeekProfileId = oldInvitation.WorkWeekProfileId,
            RoleAssignments = oldInvitation.RoleAssignments.Select(g => new InvitationRole
            {
                OrganizationId = organizationId, RoleId = g.RoleId, BranchId = g.BranchId,
                DepartmentId = g.DepartmentId, DirectReportsOnly = g.DirectReportsOnly
            }).ToList(),
            Supervisors = oldInvitation.Supervisors.Select(g => new InvitationSupervisor
            {
                OrganizationId = organizationId, SupervisorId = g.SupervisorId, Type = g.Type
            }).ToList(),
            BranchId = oldInvitation.BranchId,
            JoinedAt = oldInvitation.JoinedAt,
            CustomEmployeeCode = oldInvitation.CustomEmployeeCode,
            InvitedById = invitedById,
            ExpiresAt = expiresAt,
            Status = InvitationStatus.Pending,
            Token = "pending"
        };
}