using Clerk.BackendAPI;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Invitations;

public class RevokeInvitationRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class RevokeInvitationEndpoint(AppDbContext dbContext,
                                      IClerkBackendApi clerkClient,
                                      TimeProvider timeProvider,
                                      ICurrentUserService currentUser)
    : Endpoint<RevokeInvitationRequest>
{
    public override void Configure()
    {
        Delete("onboarding/invitations/{id}");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(RevokeInvitationRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        await dbContext.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM \"Invitations\" WHERE \"Id\" = {req.Id} AND \"OrganizationId\" = {currentUser.OrganizationId.Value} FOR UPDATE",
            ct);
        var invitation = await dbContext.Invitations
                                        .AuthorizeScope(
                                            currentUser,
                                            AppPermissions.EmployeesManage)
                                        .FirstOrDefaultAsync(i => i.Id == req.Id, ct);

        if (invitation == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        if (invitation.Status != InvitationStatus.Pending)
            throw new ApiException(400, $"Cannot revoke an invitation that is {invitation.Status}.");

        dbContext.RequireVersion(invitation, req.IfMatch);

        await InvitationProvider.RevokeAsync(clerkClient, invitation.Token);

        // Include archived candidates to satisfy their FK without bypassing organization isolation.
        var candidate = await dbContext.CandidateOnboardings
                                       .IgnoreQueryFilters(["SoftDelete"])
                                       .SingleOrDefaultAsync(c => c.InvitationId == invitation.Id, ct);

        if (candidate != null)
        {
            var pendingDispatches = await dbContext.OnboardingDispatches
                                                   .Where(d => d.CandidateOnboardingId == candidate.Id &&
                                                               d.CompletedAt == null).ToListAsync(ct);

            foreach (var dispatch in pendingDispatches)
            {
                dispatch.CompletedAt = timeProvider.GetUtcNow().UtcDateTime;
                dispatch.ProtectedPayload = string.Empty;
                dispatch.LastError = "InvitationUnavailable";
            }

            candidate.InvitationId = null;
            candidate.ConversionStatus = ConversionStatus.None;
            candidate.Status = candidate.JoiningLetterSentAt.HasValue
                                   ? CandidateStatus.JoiningLetterSent
                                   : CandidateStatus.DocumentsVerified;
            candidate.OnboardedAt = null;
            candidate.Handoff = null;
        }

        dbContext.RemoveInvitationPermanently(invitation);

        await dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        await new InvitationCancelledEvent { OrganizationId = invitation.OrganizationId }
            .PublishAsync(Mode.WaitForNone, CancellationToken.None);
        await Send.NoContentAsync(ct);
    }
}