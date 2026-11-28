using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Departments;

public class RestoreDepartmentRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class RestoreDepartmentEndpoint(AppDbContext dbContext,
                                       IStorageService storageService,
                                       ICurrentUserService currentUser)
    : Endpoint<RestoreDepartmentRequest, DepartmentResponse>
{
    public override void Configure()
    {
        Post("departments/{id}/restore");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.DepartmentsManage);
    }

    public override async Task HandleAsync(RestoreDepartmentRequest req, CancellationToken ct)
    {
        var dept = await dbContext.Departments.AuthorizeScope(
                                      currentUser,
                                      AppPermissions.DepartmentsManage)
                                  .IgnoreQueryFilters(["SoftDelete"])
                                  .Include(d => d.Assignments)
                                  .Include(d => d.ProfileImage)
                                  .FirstOrDefaultAsync(d => d.Id == req.Id && d.DeletedAt != null, ct);

        if (dept == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var branch = await dbContext.Branches.FirstOrDefaultAsync(b => b.Id == dept.BranchId, ct);

        if (branch == null)
            throw new ApiException(409, "Cannot restore because the parent branch does not exist or is inactive.");

        var duplicateExists = await dbContext.Departments
                                             .AnyAsync(
                                                 d => d.OrganizationId == dept.OrganizationId &&
                                                      d.BranchId == dept.BranchId &&
                                                      d.Id != dept.Id &&
                                                      EF.Functions.ILike(d.Name, dept.Name),
                                                 ct);

        if (duplicateExists)
        {
            throw new ApiException(
                409,
                "Cannot restore because another active department with this name already exists in this branch.");
        }

        dbContext.RequireVersion(dept, req.IfMatch);

        dept.DeletedAt = null;

        await dbContext.SaveChangesAsync(ct);

        var response = new DepartmentResponse
        {
            DeletedAt = dept.DeletedAt,
            Id = dept.Id,
            BranchId = dept.BranchId,
            BranchName = branch.Name,
            Name = dept.Name,
            EmployeeCount = dept.Assignments.Select(a => a.EmployeeId).Distinct().Count(),
            ProfileImageUrl = storageService.GetPublicUrl(dept.ProfileImage?.ObjectKey),
            ProfileImageConcurrencyToken = dept.ProfileImage?.xmin.ToString(),
            ConcurrencyToken = dept.xmin.ToString()
        };

        await Send.OkAsync(response, ct);
    }
}