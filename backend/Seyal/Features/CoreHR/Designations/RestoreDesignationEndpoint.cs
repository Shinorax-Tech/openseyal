using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Designations;

public class RestoreDesignationRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class RestoreDesignationEndpoint(AppDbContext dbContext,
                                        IStorageService storageService,
                                        ICurrentUserService currentUser)
    : Endpoint<RestoreDesignationRequest, DesignationResponse>
{
    public override void Configure()
    {
        Post("designations/{id}/restore");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.DesignationsManage);
    }

    public override async Task HandleAsync(RestoreDesignationRequest req, CancellationToken ct)
    {
        var designation = await dbContext.Designations.AuthorizeScope(
                                             currentUser,
                                             AppPermissions.DesignationsManage)
                                         .IgnoreQueryFilters(["SoftDelete"])
                                         .Include(d => d.ProfileImage)
                                         .FirstOrDefaultAsync(d => d.Id == req.Id && d.DeletedAt != null, ct);

        if (designation == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var department = await dbContext.Departments
                                        .Include(d => d.Branch)
                                        .FirstOrDefaultAsync(d => d.Id == designation.DepartmentId, ct);

        if (department == null)
            throw new ApiException(409, "Cannot restore because the parent department does not exist or is inactive.");

        if (designation.ParentDesignationId.HasValue)
        {
            var parent = await dbContext.Designations
                                        .IgnoreQueryFilters(["SoftDelete"])
                                        .FirstOrDefaultAsync(d => d.Id == designation.ParentDesignationId, ct);

            if (parent is not { DeletedAt: null })
                throw new ApiException(409, "Cannot restore this designation because its parent is currently deleted.");

            if (parent.DepartmentId != designation.DepartmentId)
            {
                throw new ApiException(
                    409,
                    "Cannot restore this designation because its parent belongs to a different department.");
            }
        }

        var duplicateExists = await dbContext.Designations
                                             .AnyAsync(
                                                 d => d.OrganizationId == designation.OrganizationId &&
                                                      d.DepartmentId == designation.DepartmentId &&
                                                      d.Id != designation.Id &&
                                                      d.ParentDesignationId == designation.ParentDesignationId &&
                                                      EF.Functions.ILike(d.Title, designation.Title),
                                                 ct);

        if (duplicateExists)
        {
            throw new ApiException(
                409,
                "Cannot restore because another active designation with this title already exists in this department.");
        }

        dbContext.RequireVersion(designation, req.IfMatch);

        designation.DeletedAt = null;

        await dbContext.SaveChangesAsync(ct);

        var response = new DesignationResponse
        {
            DeletedAt = designation.DeletedAt,
            Id = designation.Id,
            DepartmentId = designation.DepartmentId,
            DepartmentName = department.Name,
            BranchId = department.BranchId,
            BranchName = department.Branch.Name,
            Title = designation.Title,
            ParentDesignationId = designation.ParentDesignationId,
            ParentDesignationTitle = designation.ParentDesignationId.HasValue
                                         ? await dbContext
                                                 .Designations.Where(d => d.Id == designation.ParentDesignationId)
                                                 .Select(d => d.Title).FirstOrDefaultAsync(ct)
                                         : null,
            Level = 0,
            ProfileImageUrl = storageService.GetPublicUrl(designation.ProfileImage?.ObjectKey),
            ProfileImageConcurrencyToken = designation.ProfileImage?.xmin.ToString(),
            ConcurrencyToken = designation.xmin.ToString()
        };

        await Send.OkAsync(response, ct);
    }
}