using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.PayDeductions;

public class GetPayDeductionRequest
{
    public Guid Id { get; set; }

    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetPayDeductionEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetPayDeductionRequest, PayDeductionResponse>
{
    public override void Configure()
    {
        Get("{id}");
        Group<PayDeductionGroup>();
    }

    public override async Task HandleAsync(GetPayDeductionRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var query = dbContext.PayDeductions.AuthorizeAnyScope(
                                 currentUser,
                                 [
                                     AppPermissions.PayrollRead, AppPermissions.PayDeductionsManage,
                                     AppPermissions.AttendanceRead
                                 ],
                                 true)
                             .AsNoTracking();

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var response = await query.Where(d => d.Id == req.Id)
                                  .Select(PayDeductionResponse.Projection)
                                  .FirstOrDefaultAsync(ct);

        if (response == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(response, ct);
    }
}