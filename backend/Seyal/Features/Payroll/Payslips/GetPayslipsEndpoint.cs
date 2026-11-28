using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Payslips;

public class GetPayslipsRequest : GridifyQuery { }

public class GetPayslipsEndpoint(AppDbContext dbContext,
                                 ICurrentUserService currentUser)
    : Endpoint<GetPayslipsRequest, Paging<PayslipResponse>>
{
    public override void Configure()
    {
        Get("");
        Group<PayslipGroup>();
        PermissionsAll(AppPermissions.PayrollRead);
    }

    public override async Task HandleAsync(GetPayslipsRequest req, CancellationToken ct)
    {
        var query = dbContext.PaySlips.AuthorizeScope(
            currentUser,
            AppPermissions.PayrollRead).AsNoTracking();

        var result = await query
                           .Select(PayslipResponse.Projection(dbContext.Branches, false))
                           .GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}