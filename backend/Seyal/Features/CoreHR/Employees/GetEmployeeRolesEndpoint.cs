using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Employees;

public class GetEmployeeRolesRequest
{
    public Guid Id { get; set; }
}

public class GetEmployeeRolesEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetEmployeeRolesRequest, List<RoleAssignmentResponse>>
{
    public override void Configure()
    {
        Get("employees/{id}/roles");
        Group<CoreHRGroup>();
    }

    public override async Task HandleAsync(GetEmployeeRolesRequest req, CancellationToken ct)
    {
        var employee = await dbContext.Employees.AuthorizeAnyScope(
                                          currentUser,
                                          [
                                              AppPermissions.EmployeesRead, AppPermissions.RolesManage,
                                              AppPermissions.RoleAssignmentsManage
                                          ],
                                          true)
                                      .AsNoTracking()
                                      .FirstOrDefaultAsync(e => e.Id == req.Id, ct);

        if (employee == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        // Access Control: Self, Supervisor, or someone with Roles/Employees read permissions
        var hasPermission = HttpContext.User.HasClaim("permissions", AppPermissions.RolesManage) ||
                            HttpContext.User.HasClaim("permissions", AppPermissions.RoleAssignmentsManage) ||
                            HttpContext.User.HasClaim("permissions", AppPermissions.EmployeesRead);
        var isSelf = currentUser.EmployeeId == req.Id;
        var isSupervisor = employee.Supervisors.Any(s => s.SupervisorId == currentUser.EmployeeId);

        if (!hasPermission && !isSelf && !isSupervisor)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var roles = await dbContext.UserRoles.AsNoTracking()
                                   .Where(g => g.UserId == employee.UserId &&
                                               g.OrganizationId == employee.OrganizationId)
                                   .Select(g => new RoleAssignmentResponse(
                                       g.Id,
                                       g.RoleId,
                                       g.Role.Name,
                                       g.BranchId,
                                       g.Branch != null ? g.Branch.Name : null,
                                       g.xmin.ToString(),
                                       g.DepartmentId,
                                       g.Department != null ? g.Department.Name : null,
                                       g.DirectReportsOnly))
                                   .ToListAsync(ct);

        await RoleAssignmentAccess.PopulateAsync(dbContext, currentUser, employee.Id, roles, ct);
        await Send.OkAsync(roles, ct);
    }
}