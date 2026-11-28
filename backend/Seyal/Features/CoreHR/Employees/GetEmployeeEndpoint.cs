using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Employees;

public class GetEmployeeRequest
{
    public Guid Id { get; set; }
}

public class GetEmployeeEndpoint(AppDbContext dbContext,
                                 ICurrentUserService currentUser,
                                 IStorageService storageService)
    : Endpoint<GetEmployeeRequest, EmployeeResponse>
{
    public override void Configure()
    {
        Get("employees/{id}");
        Group<CoreHRGroup>();
    }

    public override async Task HandleAsync(GetEmployeeRequest req, CancellationToken ct)
    {
        var hasReadPermission = HttpContext.User.HasClaim("permissions", AppPermissions.EmployeesRead);
        var isSelf = currentUser.EmployeeId == req.Id;

        if (!hasReadPermission && !isSelf)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var cdnPrefix = storageService.PublicCdnPrefix;

        var employee = await dbContext.Employees.AuthorizeScope(
                                          currentUser,
                                          AppPermissions.EmployeesRead,
                                          true)
                                      .AsNoTracking()
                                      .Where(e => e.Id == req.Id)
                                      .Select(EmployeeResponseProjection.Selector(cdnPrefix))
                                      .FirstOrDefaultAsync(ct);

        if (employee == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await RoleAssignmentAccess.PopulateAsync(dbContext, currentUser, employee.Id, employee.RoleAssignments, ct);
        await Send.OkAsync(employee, ct);
    }
}