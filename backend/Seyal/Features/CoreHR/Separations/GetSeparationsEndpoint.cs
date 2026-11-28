using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Separations;

public class GetSeparationsRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetSeparationsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetSeparationsRequest, Paging<SeparationResponse>>
{
    public override void Configure()
    {
        Get("separations");
        Group<CoreHRGroup>();
    }

    public override async Task HandleAsync(GetSeparationsRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var query = dbContext.EmployeeSeparations.AuthorizeScope(
            currentUser,
            AppPermissions.EmployeesRead).AsNoTracking();

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        // Access Control: Limit to self or direct subordinates if they lack global read permissions

        var result = await query
                           .Select(s => new SeparationResponse
                           {
                               DeletedAt = s.DeletedAt,
                               Id = s.Id,
                               EmployeeId = s.EmployeeId,
                               EmployeeCode = s.Employee.EmployeeCode,
                               EmployeeName = s.Employee.User.FirstName + " " + s.Employee.User.LastName,
                               BranchId = s.BranchId,
                               BranchName = s.BranchName,
                               DepartmentId = s.DepartmentId,
                               DepartmentName = s.DepartmentName,
                               SeparationType = s.SeparationType,
                               NoticeDate = s.NoticeDate,
                               LastWorkingDay = s.LastWorkingDay,
                               Reason = s.Reason,
                               Pf = s.Pf,
                               SettlementDone = s.SettlementDone,
                               SettlementDate = s.SettlementDate,
                               UpdatedById = s.UpdatedById,
                               UpdatedByName = s.UpdatedBy != null
                                                   ? s.UpdatedBy.User.FirstName + " " + s.UpdatedBy.User.LastName
                                                   : null,
                               ConcurrencyToken = s.xmin.ToString()
                           })
                           .GridifyAsync(req, ct);

        await SeparationAccess.PopulateAsync(dbContext, currentUser, HttpContext.User, result.Data, ct);
        await Send.OkAsync(result, ct);
    }
}