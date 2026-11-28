using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Identity.ProfileImages;

public class DeleteMeImageEndpoint(ICurrentUserService currentUser, IProfileImageService imageService)
    : EndpointWithoutRequest
{
    public override void Configure()
    {
        Delete("me/profile-image");
        Group<IdentityGroup>();
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (currentUser.UserId == null)
        {
            await Send.UnauthorizedAsync(ct);

            return;
        }

        if (!ConcurrencyTokenHelper.TryParseHeader(HttpContext.Request.Headers.IfMatch.ToString(), out var xmin))
            throw new ApiException(400, "Invalid If-Match.");

        bool deleted;

        try
        {
            deleted = await imageService.DeleteImageAsync(currentUser.UserId.Value, ImageType.User, xmin, ct);
        }
        catch (ProfileImageConcurrencyException)
        {
            throw new ApiException(412, "Precondition Failed: The profile image has been modified by another user.");
        }

        if (!deleted)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.NoContentAsync(ct);
    }
}