using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Payslips;

public class GetPayslipRequest
{
    public Guid Id { get; set; }
}

public class GetPayslipEndpoint(AppDbContext dbContext,
                                ICurrentUserService currentUser) : Endpoint<GetPayslipRequest, PayslipResponse>
{
    public override void Configure()
    {
        Get("{id}");
        Group<PayslipGroup>();
        PermissionsAll(AppPermissions.PayrollRead);
    }

    public override async Task HandleAsync(GetPayslipRequest req, CancellationToken ct)
    {
        var payslip = await dbContext.PaySlips.AuthorizeScope(
                                         currentUser,
                                         AppPermissions.PayrollRead)
                                     .AsNoTracking()
                                     .Where(p => p.Id == req.Id)
                                     .Select(PayslipResponse.Projection(dbContext.Branches))
                                     .FirstOrDefaultAsync(ct);

        if (payslip == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(payslip, ct);
    }
}