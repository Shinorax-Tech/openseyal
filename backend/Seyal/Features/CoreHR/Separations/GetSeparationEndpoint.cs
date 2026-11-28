using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Separations;

public class GetSeparationRequest
{
    public Guid Id { get; set; }
}

public class GetSeparationEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetSeparationRequest, SeparationResponse>
{
    public override void Configure()
    {
        Get("separations/{id}");
        Group<CoreHRGroup>();
    }

    public override async Task HandleAsync(GetSeparationRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var separation = await dbContext.EmployeeSeparations.AuthorizeScope(
                                            currentUser,
                                            AppPermissions.EmployeesRead,
                                            true)
                                        .AsNoTracking()
                                        .Include(s => s.Employee)
                                        .ThenInclude(e => e.User)
                                        .Include(s => s.Employee).ThenInclude(e => e.Branch)
                                        .Include(s => s.Employee).ThenInclude(e => e.Department)
                                        .Include(s => s.UpdatedBy)
                                        .ThenInclude(e => e!.User)
                                        .FirstOrDefaultAsync(s => s.Id == req.Id, ct);

        if (separation == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var response = new SeparationResponse
        {
            DeletedAt = separation.DeletedAt,
            Id = separation.Id,
            EmployeeId = separation.EmployeeId,
            EmployeeCode = separation.Employee.EmployeeCode,
            EmployeeName = separation.Employee.User.FirstName + " " + separation.Employee.User.LastName,
            BranchId = separation.BranchId,
            BranchName = separation.BranchName,
            DepartmentId = separation.DepartmentId,
            DepartmentName = separation.DepartmentName,
            SeparationType = separation.SeparationType,
            NoticeDate = separation.NoticeDate,
            LastWorkingDay = separation.LastWorkingDay,
            Reason = separation.Reason,
            Pf = separation.Pf,
            SettlementDone = separation.SettlementDone,
            SettlementDate = separation.SettlementDate,
            UpdatedById = separation.UpdatedById,
            UpdatedByName = separation.UpdatedBy != null
                                ? separation.UpdatedBy.User.FirstName + " " + separation.UpdatedBy.User.LastName
                                : null,
            ConcurrencyToken = separation.xmin.ToString()
        };

        await SeparationAccess.PopulateAsync(dbContext, currentUser, HttpContext.User, [response], ct);
        await Send.OkAsync(response, ct);
    }
}