using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.ProfileImages;

public class DeleteOrganizationImageEndpoint(ICurrentUserService currentUser, IProfileImageService imageService)
    : Endpoint<DeleteImageRequest>
{
    public override void Configure()
    {
        Delete("organizations/{id}/profile-image");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.OrganizationManage);
    }

    public override async Task HandleAsync(DeleteImageRequest req, CancellationToken ct)
    {
        currentUser.EnsureScope(AppPermissions.OrganizationManage, null);

        if (req.Id != currentUser.OrganizationId)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        if (!ConcurrencyTokenHelper.TryParseHeader(req.IfMatch, out var xmin))
            throw new ApiException(400, "Invalid If-Match.");

        bool deleted;

        try
        {
            deleted = await imageService.DeleteImageAsync(req.Id, ImageType.Organization, xmin, ct);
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