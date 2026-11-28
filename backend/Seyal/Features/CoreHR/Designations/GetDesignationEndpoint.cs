using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Designations;

public class GetDesignationRequest
{
    public Guid Id { get; set; }
}

public class GetDesignationEndpoint(AppDbContext dbContext,
                                    IStorageService storageService,
                                    ICurrentUserService currentUser)
    : Endpoint<GetDesignationRequest, DesignationResponse>
{
    public override void Configure()
    {
        Get("designations/{id}");
        Group<CoreHRGroup>();
        Definition.AnyPermission(AppPermissions.DesignationsManage, AppPermissions.EmployeesRead);
    }

    public override async Task HandleAsync(GetDesignationRequest req, CancellationToken ct)
    {
        var cdnPrefix = storageService.PublicCdnPrefix;

        var designation = await dbContext.Designations.AuthorizeAnyScope(
                                             currentUser,
                                             [AppPermissions.DesignationsManage, AppPermissions.EmployeesRead])
                                         .AsNoTracking()
                                         .Where(d => d.Id == req.Id)
                                         .Select(DesignationResponse.Projection(cdnPrefix))
                                         .FirstOrDefaultAsync(ct);

        if (designation == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(designation, ct);
    }
}