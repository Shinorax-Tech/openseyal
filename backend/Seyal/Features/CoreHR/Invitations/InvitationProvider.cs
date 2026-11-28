using Clerk.BackendAPI;
using Clerk.BackendAPI.Models.Errors;
using Seyal.Features.CoreHR.PreOnboarding;

namespace Seyal.Features.CoreHR.Invitations;

internal static class InvitationProvider
{
    public static async Task RevokeAsync(IClerkBackendApi clerk, string token)
    {
        // Candidate reservations have no provider invitation until dispatch completes.
        if (CandidateAcceptance.IsPendingDispatch(token))
            return;

        try
        {
            await clerk.Invitations.RevokeAsync(token);
        }
        catch (ClerkErrors ex) when (ex.Payload.Errors.Count > 0 &&
                                     ex.Payload.Errors.All(e => e.Code is
                                                                    "invitation_already_revoked" or
                                                                    "resource_not_found"))
        {
            // A previous attempt or a dashboard action already removed the provider invitation.
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new ApiException(502, "Failed to revoke invitation with identity provider. Please try again.");
        }
    }
}