using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Benefits;

public class GetBenefitComponentRequest
{
    public Guid Id { get; set; }
}

public class GetBenefitComponentEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetBenefitComponentRequest, BenefitComponentResponse>
{
    public override void Configure()
    {
        Get("{id}");
        Group<BenefitComponentGroup>();
        Definition.AnyPermission(AppPermissions.PayrollRead, AppPermissions.PayrollManage);
    }

    public override async Task HandleAsync(GetBenefitComponentRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var component = await dbContext.BenefitComponents
                                       .AsNoTracking()
                                       .Where(c => c.Id == req.Id && c.OrganizationId == organizationId)
                                       .Select(BenefitComponentResponse.Projection)
                                       .FirstOrDefaultAsync(ct);

        if (component == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(component, ct);
    }
}