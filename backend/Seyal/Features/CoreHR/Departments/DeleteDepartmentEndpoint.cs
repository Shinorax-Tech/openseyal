using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Departments;

public class DeleteDepartmentRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class DeleteDepartmentEndpoint(AppDbContext dbContext,
                                      ICurrentUserService currentUser) : Endpoint<DeleteDepartmentRequest>
{
    public override void Configure()
    {
        Delete("departments/{id}");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.DepartmentsManage);
    }

    public override async Task HandleAsync(DeleteDepartmentRequest req, CancellationToken ct)
    {
        var department = await dbContext.Departments
                                        .AuthorizeScope(
                                            currentUser,
                                            AppPermissions.DepartmentsManage).FirstOrDefaultAsync(
                                            d => d.Id == req.Id,
                                            ct);

        if (department == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(department, req.IfMatch);

        var assignedEmployeesCount = await dbContext.Employees.CountAsync(e => e.DepartmentId == req.Id, ct);

        if (assignedEmployeesCount > 0)
        {
            throw new ApiException(
                409,
                $"Cannot delete this department because {assignedEmployeesCount} employee(s) are currently assigned to it.");
        }

        var assignedDesignationsCount = await dbContext.Designations.CountAsync(d => d.DepartmentId == req.Id, ct);

        if (assignedDesignationsCount > 0)
        {
            throw new ApiException(
                409,
                $"Cannot delete this department because {assignedDesignationsCount} designation(s) are currently assigned to it. Reassign or delete them first.");
        }

        dbContext.Departments.Remove(department);

        await dbContext.SaveChangesAsync(ct);

        await Send.NoContentAsync(ct);
    }
}