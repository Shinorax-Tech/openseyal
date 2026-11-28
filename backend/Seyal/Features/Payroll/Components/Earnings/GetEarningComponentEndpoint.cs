using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Earnings;

public class GetEarningComponentRequest
{
    public Guid Id { get; set; }
}

public class GetEarningComponentEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetEarningComponentRequest, EarningComponentResponse>
{
    public override void Configure()
    {
        Get("{id}");
        Group<EarningComponentGroup>();
        Definition.AnyPermission(AppPermissions.PayrollRead, AppPermissions.PayrollManage);
    }

    public override async Task HandleAsync(GetEarningComponentRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var component = await dbContext.EarningComponents
                                       .AsNoTracking()
                                       .Where(c => c.Id == req.Id && c.OrganizationId == organizationId)
                                       .Select(EarningComponentResponse.Projection)
                                       .FirstOrDefaultAsync(ct);

        if (component == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(component, ct);
    }
}