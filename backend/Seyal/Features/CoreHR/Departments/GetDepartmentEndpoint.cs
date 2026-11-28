using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Departments;

public class GetDepartmentRequest
{
    public Guid Id { get; set; }
}

public class GetDepartmentEndpoint(AppDbContext dbContext,
                                   IStorageService storageService,
                                   ICurrentUserService currentUser)
    : Endpoint<GetDepartmentRequest, DepartmentResponse>
{
    public override void Configure()
    {
        Get("departments/{id}");
        Group<CoreHRGroup>();
        Definition.AnyPermission(AppPermissions.DepartmentsManage, AppPermissions.EmployeesRead);
    }

    public override async Task HandleAsync(GetDepartmentRequest req, CancellationToken ct)
    {
        var cdnPrefix = storageService.PublicCdnPrefix;

        var department = await dbContext.Departments.AuthorizeAnyScope(
                                            currentUser,
                                            [AppPermissions.DepartmentsManage, AppPermissions.EmployeesRead])
                                        .AsNoTracking()
                                        .Where(d => d.Id == req.Id)
                                        .Select(DepartmentResponse.Projection(cdnPrefix))
                                        .FirstOrDefaultAsync(ct);

        if (department == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(department, ct);
    }
}