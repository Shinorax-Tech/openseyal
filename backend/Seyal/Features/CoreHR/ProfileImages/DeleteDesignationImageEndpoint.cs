using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.ProfileImages;

public class DeleteDesignationImageEndpoint(AppDbContext dbContext,
                                            IProfileImageService imageService,
                                            ICurrentUserService currentUser)
    : Endpoint<DeleteImageRequest>
{
    public override void Configure()
    {
        Delete("designations/{id}/profile-image");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.DesignationsManage);
    }

    public override async Task HandleAsync(DeleteImageRequest req, CancellationToken ct)
    {
        var designationExists = await dbContext.Designations
                                               .AuthorizeScope(
                                                   currentUser,
                                                   AppPermissions.DesignationsManage).AnyAsync(d => d.Id == req.Id, ct);

        if (!designationExists)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        if (!ConcurrencyTokenHelper.TryParseHeader(req.IfMatch, out var xmin))
            throw new ApiException(400, "Invalid If-Match.");

        bool deleted;

        try
        {
            deleted = await imageService.DeleteImageAsync(req.Id, ImageType.Designation, xmin, ct);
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