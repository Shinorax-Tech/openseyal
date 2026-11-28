using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Reimbursements;

public class DeleteReimbursementComponentRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Guid Id { get; set; }
}

public class DeleteReimbursementComponentEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<DeleteReimbursementComponentRequest>
{
    public override void Configure()
    {
        Delete("{id}");
        Group<ReimbursementComponentGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
        Definition.RequirePermission(AppPermissions.ReimbursementsManage, true);
    }

    public override async Task HandleAsync(DeleteReimbursementComponentRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var component = await dbContext.ReimbursementComponents
                                       .FirstOrDefaultAsync(
                                           c => c.Id == req.Id && c.OrganizationId == organizationId,
                                           ct);

        if (component == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion<ReimbursementComponent>(component, req.IfMatch);

        dbContext.ReimbursementComponents.Remove(component);

        await dbContext.SaveChangesAsync(ct);

        await Send.NoContentAsync(ct);
    }
}