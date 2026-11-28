using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.ProfileImages;

public class DeleteEmployeeImageEndpoint(AppDbContext dbContext,
                                         IProfileImageService imageService,
                                         ICurrentUserService currentUser)
    : Endpoint<DeleteImageRequest>
{
    public override void Configure()
    {
        Delete("employees/{id}/profile-image");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(DeleteImageRequest req, CancellationToken ct)
    {
        var employeeExists = await dbContext.Employees
                                            .AuthorizeScope(currentUser, AppPermissions.EmployeesManage)
                                            .AnyAsync(e => e.Id == req.Id, ct);

        if (!employeeExists)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        if (!ConcurrencyTokenHelper.TryParseHeader(req.IfMatch, out var xmin))
            throw new ApiException(400, "Invalid If-Match.");

        bool deleted;

        try
        {
            deleted = await imageService.DeleteImageAsync(req.Id, ImageType.Employee, xmin, ct);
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