using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.ProfileImages;

public class UpdateDesignationImageEndpoint(AppDbContext dbContext,
                                            IProfileImageService imageService,
                                            ICurrentUserService currentUser)
    : Endpoint<UploadImageRequest, ProfileImageResponse>
{
    public override void Configure()
    {
        Put("designations/{id}/profile-image");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.DesignationsManage);
        AllowFileUploads();
    }

    public override async Task HandleAsync(UploadImageRequest req, CancellationToken ct)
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

        var response = await imageService.UpsertImageAsync(req.Id, ImageType.Designation, req.File, ct);
        await Send.OkAsync(response, ct);
    }
}