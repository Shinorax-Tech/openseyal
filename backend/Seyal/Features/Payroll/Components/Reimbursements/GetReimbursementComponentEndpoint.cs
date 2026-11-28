using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Reimbursements;

public class GetReimbursementComponentRequest
{
    public Guid Id { get; set; }
}

public class GetReimbursementComponentEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetReimbursementComponentRequest, ReimbursementComponentResponse>
{
    public override void Configure()
    {
        Get("{id}");
        Group<ReimbursementComponentGroup>();
        Definition.AnyPermission(AppPermissions.PayrollRead, AppPermissions.PayrollManage);
    }

    public override async Task HandleAsync(GetReimbursementComponentRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var component = await dbContext.ReimbursementComponents
                                       .AsNoTracking()
                                       .Where(c => c.Id == req.Id && c.OrganizationId == organizationId)
                                       .Select(ReimbursementComponentResponse.Projection)
                                       .FirstOrDefaultAsync(ct);

        if (component == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(component, ct);
    }
}