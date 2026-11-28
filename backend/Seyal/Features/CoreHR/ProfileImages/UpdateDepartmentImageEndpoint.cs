using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.ProfileImages;

public class UpdateDepartmentImageEndpoint(AppDbContext dbContext,
                                           IProfileImageService imageService,
                                           ICurrentUserService currentUser)
    : Endpoint<UploadImageRequest, ProfileImageResponse>
{
    public override void Configure()
    {
        Put("departments/{id}/profile-image");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.DepartmentsManage);
        AllowFileUploads();
    }

    public override async Task HandleAsync(UploadImageRequest req, CancellationToken ct)
    {
        var departmentExists = await dbContext.Departments
                                              .AuthorizeScope(
                                                  currentUser,
                                                  AppPermissions.DepartmentsManage).AnyAsync(d => d.Id == req.Id, ct);

        if (!departmentExists)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var response = await imageService.UpsertImageAsync(req.Id, ImageType.Department, req.File, ct);
        await Send.OkAsync(response, ct);
    }
}