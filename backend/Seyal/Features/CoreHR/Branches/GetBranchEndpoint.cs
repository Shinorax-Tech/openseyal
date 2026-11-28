using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Branches;

public class GetBranchRequest
{
    public Guid Id { get; set; }
}

public class GetBranchEndpoint(AppDbContext dbContext,
                               ICurrentUserService currentUser) : Endpoint<GetBranchRequest, BranchResponse>
{
    public override void Configure()
    {
        Get("branches/{id}");
        Group<CoreHRGroup>();
        Definition.AnyPermission(
            AppPermissions.OrganizationManage,
            AppPermissions.EmployeesRead,
            AppPermissions.EmployeesManage,
            AppPermissions.AttendanceManage,
            AppPermissions.PayrollRead);
    }

    public override async Task HandleAsync(GetBranchRequest req, CancellationToken ct)
    {
        var branch = await dbContext.Branches.AuthorizeAnyScope(
                                        currentUser,
                                        [
                                            AppPermissions.OrganizationManage, AppPermissions.EmployeesRead,
                                            AppPermissions.EmployeesManage, AppPermissions.AttendanceManage,
                                            AppPermissions.PayrollRead
                                        ])
                                    .AsNoTracking()
                                    .Where(b => b.Id == req.Id)
                                    .Select(BranchResponse.Projection())
                                    .FirstOrDefaultAsync(ct);

        if (branch == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(branch, ct);
    }
}