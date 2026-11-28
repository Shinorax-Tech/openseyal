using Clerk.BackendAPI;
using Clerk.BackendAPI.Models.Components;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Identity.Profile;

public class IdentityBootstrapEndpoint(IClerkBackendApi clerkClient,
                                       ClerkUserProvisioningService provisioning)
    : EndpointWithoutRequest<IdentityBootstrapResponse>
{
    public override void Configure()
    {
        Post("identity/bootstrap");
        Group<IdentityGroup>();

        // A verified Clerk session is sufficient; local membership may not exist yet.
        Claims("sub");
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var clerkId = User.FindFirst("sub")?.Value;

        if (string.IsNullOrWhiteSpace(clerkId))
        {
            await Send.UnauthorizedAsync(ct);

            return;
        }

        User? user;

        try
        {
            var response = await clerkClient.Users.GetAsync(clerkId);
            user = response.User;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new ApiException(502, "Unable to prepare your workspace. Please try again.");
        }

        if (user == null || user.Id != clerkId || user.Banned || user.Locked || user.Deprovisioned == true)
        {
            await Send.UnauthorizedAsync(ct);

            return;
        }

        var result = await provisioning.ProvisionAsync(
                         new()
                         {
                             Id = user.Id,
                             FirstName = user.FirstName,
                             LastName = user.LastName,
                             PrimaryEmailAddressId = user.PrimaryEmailAddressId,
                             PublicMetadata = user.PublicMetadata,
                             EmailAddresses = user.EmailAddresses.Select(email => new ClerkEmailAddress
                             {
                                 Id = email.Id ?? string.Empty,
                                 EmailAddress = email.EmailAddressValue,
                                 Verification = new()
                                     { Status = VerificationStatus(email.Verification)?.ToLowerInvariant() }
                             }).ToList()
                         },
                         ct);
        await Send.OkAsync(result, ct);
    }

    internal static string? VerificationStatus(Verification? verification)
        => verification?.Ticket?.Status.ToString() ??
           verification?.Admin?.Status.ToString() ??
           verification?.FromOAuth?.Status.ToString() ??
           verification?.Otp?.Status.ToString() ??
           verification?.EmailLink?.Status.ToString() ??
           verification?.VerificationSCIM?.Status.ToString() ??
           verification?.VerificationSAMLVerificationEmailAddressSAML?.Status.ToString();
}