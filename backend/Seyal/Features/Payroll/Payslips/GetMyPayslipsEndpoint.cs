using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Payslips;

public class GetMyPayslipsRequest : GridifyQuery { }

public class GetMyPayslipsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetMyPayslipsRequest, Paging<PayslipResponse>>
{
    public override void Configure()
    {
        Get("me");
        Group<PayslipGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetMyPayslipsRequest req, CancellationToken ct)
    {
        var employeeId = currentUser.EmployeeId!.Value;

        // Employees can only see their own Generated or Paid slips.
        var query = dbContext.PaySlips.AuthorizeScope(currentUser, "", true)
                             .AsNoTracking()
                             .Where(p => p.EmployeeId == employeeId &&
                                         (p.Status == PayslipStatus.Generated || p.Status == PayslipStatus.Paid));

        var result = await query
                           .Select(PayslipResponse.Projection(dbContext.Branches, false))
                           .GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}