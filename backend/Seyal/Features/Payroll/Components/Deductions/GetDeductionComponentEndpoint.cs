using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Deductions;

public class GetDeductionComponentRequest
{
    public Guid Id { get; set; }
}

public class GetDeductionComponentEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetDeductionComponentRequest, DeductionComponentResponse>
{
    public override void Configure()
    {
        Get("{id}");
        Group<DeductionComponentGroup>();
        Definition.AnyPermission(AppPermissions.PayrollRead, AppPermissions.PayrollManage);
    }

    public override async Task HandleAsync(GetDeductionComponentRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var component = await dbContext.DeductionComponents
                                       .AsNoTracking()
                                       .Where(c => c.Id == req.Id && c.OrganizationId == organizationId)
                                       .Select(DeductionComponentResponse.Projection)
                                       .FirstOrDefaultAsync(ct);

        if (component == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(component, ct);
    }
}