using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Payslips;

public class GetMyPayslipRequest
{
    public Guid Id { get; set; }
}

public class GetMyPayslipEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetMyPayslipRequest, PayslipResponse>
{
    public override void Configure()
    {
        Get("me/{id}");
        Group<PayslipGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetMyPayslipRequest req, CancellationToken ct)
    {
        var employeeId = currentUser.EmployeeId!.Value;

        var payslip = await dbContext.PaySlips.AuthorizeScope(currentUser, "", true)
                                     .AsNoTracking()
                                     .Where(p => p.Id == req.Id && p.EmployeeId == employeeId)
                                     .Select(PayslipResponse.Projection(dbContext.Branches))
                                     .FirstOrDefaultAsync(ct);

        if (payslip == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        if (payslip.Status is not (PayslipStatus.Generated or PayslipStatus.Paid))
            throw new ApiException(403, "You do not have access to this payslip yet as it is not finalized.");

        await Send.OkAsync(payslip, ct);
    }
}