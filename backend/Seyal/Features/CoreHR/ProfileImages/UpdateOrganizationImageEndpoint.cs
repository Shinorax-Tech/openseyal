using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.ProfileImages;

public class UpdateOrganizationImageEndpoint(AppDbContext dbContext,
                                             ICurrentUserService currentUser,
                                             IProfileImageService imageService)
    : Endpoint<UploadImageRequest, ProfileImageResponse>
{
    public override void Configure()
    {
        Put("organizations/{id}/profile-image");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.OrganizationManage);
        AllowFileUploads();
    }

    public override async Task HandleAsync(UploadImageRequest req, CancellationToken ct)
    {
        currentUser.EnsureScope(AppPermissions.OrganizationManage, null);

        if (req.Id != currentUser.OrganizationId)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var organizationExists = await dbContext.Organizations.AnyAsync(c => c.Id == req.Id, ct);

        if (!organizationExists)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var response = await imageService.UpsertImageAsync(req.Id, ImageType.Organization, req.File, ct);
        await Send.OkAsync(response, ct);
    }
}