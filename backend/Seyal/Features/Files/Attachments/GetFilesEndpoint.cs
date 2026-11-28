using Seyal.Data;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Files.Attachments;

public class GetFilesRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetFilesEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetFilesRequest, Paging<FileResponse>>
{
    public override void Configure()
    {
        Get("attachments");
        Group<FileGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetFilesRequest req, CancellationToken ct)
    {
        var query = dbContext.Files.ScopeFiles(dbContext, currentUser).AsNoTracking();

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var result = await query
                           .Select(f => new FileResponse
                           {
                               DeletedAt = f.DeletedAt,
                               Id = f.Id, RequirementId = f.RequirementId, RequirementName = f.RequirementName,
                               EmployeeId = f.EmployeeId,
                               EmployeeCode = f.Employee != null ? f.Employee.EmployeeCode : null,
                               EmployeeName = f.Employee != null
                                                  ? f.Employee.User.FirstName + " " + f.Employee.User.LastName
                                                  : null,
                               BranchId = f.BranchId,
                               BranchName = f.BranchName,
                               DepartmentId = f.Employee != null ? f.Employee.DepartmentId : null,
                               DepartmentName = f.Employee != null && f.Employee.Department != null
                                                    ? f.Employee.Department.Name
                                                    : null,
                               UploadedById = f.UploadedById,
                               UploadedByCandidateId = f.UploadedByCandidateId,
                               UploadedByName = f.UploadedBy != null
                                                    ? f.UploadedBy.User.FirstName + " " + f.UploadedBy.User.LastName
                                                    : null,
                               Name = f.Name,
                               ContentType = f.ContentType,
                               SizeInBytes = f.SizeInBytes,
                               FileType = f.FileType,
                               Purpose = f.Purpose,
                               ExpiryDate = f.ExpiryDate,
                               VerificationStatus = f.VerificationStatus,
                               VerifiedById = f.VerifiedById,
                               VerifiedByName = f.VerifiedBy != null
                                                    ? f.VerifiedBy.User.FirstName + " " + f.VerifiedBy.User.LastName
                                                    : null,
                               VerifiedAt = f.VerifiedAt,
                               VerificationNotes = f.VerificationNotes,
                               CreatedAt = f.CreatedAt,
                               ConcurrencyToken = f.xmin.ToString()
                           })
                           .GridifyAsync(req, ct);

        await FileActionAccess.PopulateAsync(dbContext, currentUser, result.Data, ct, HttpContext.User);
        await Send.OkAsync(result, ct);
    }
}