using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Adjustments;

public class GetPayrollAdjustmentRequest
{
    public Guid Id { get; set; }

    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetPayrollAdjustmentEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetPayrollAdjustmentRequest, PayrollAdjustmentResponse>
{
    public override void Configure()
    {
        Get("{id}");
        Group<PayrollAdjustmentGroup>();
    }

    public override async Task HandleAsync(GetPayrollAdjustmentRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var query = dbContext.PayrollAdjustments.AuthorizeAnyScope(
                                 currentUser,
                                 [AppPermissions.PayrollRead, AppPermissions.PayrollManage],
                                 true)
                             .AsNoTracking();
        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var response = await query.Where(a => a.Id == req.Id)
                                  .Select(
                                      PayrollAdjustmentResponse.Projection(
                                          dbContext.Branches,
                                          PayrollAdjustmentPeriods.Finalized(dbContext)))
                                  .FirstOrDefaultAsync(ct);

        if (response == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(response, ct);
    }
}