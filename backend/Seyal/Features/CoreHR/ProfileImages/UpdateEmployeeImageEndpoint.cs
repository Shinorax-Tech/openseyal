using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.ProfileImages;

public class UpdateEmployeeImageEndpoint(AppDbContext dbContext,
                                         IProfileImageService imageService,
                                         ICurrentUserService currentUser)
    : Endpoint<UploadImageRequest, ProfileImageResponse>
{
    public override void Configure()
    {
        Put("employees/{id}/profile-image");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.EmployeesManage);
        AllowFileUploads();
    }

    public override async Task HandleAsync(UploadImageRequest req, CancellationToken ct)
    {
        var employeeExists = await dbContext.Employees
                                            .AuthorizeScope(currentUser, AppPermissions.EmployeesManage)
                                            .AnyAsync(e => e.Id == req.Id, ct);

        if (!employeeExists)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var response = await imageService.UpsertImageAsync(req.Id, ImageType.Employee, req.File, ct);
        await Send.OkAsync(response, ct);
    }
}