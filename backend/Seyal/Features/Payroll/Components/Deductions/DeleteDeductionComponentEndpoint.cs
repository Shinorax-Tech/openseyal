using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Deductions;

public class DeleteDeductionComponentRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Guid Id { get; set; }
}

public class DeleteDeductionComponentEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<DeleteDeductionComponentRequest>
{
    public override void Configure()
    {
        Delete("{id}");
        Group<DeductionComponentGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
    }

    public override async Task HandleAsync(DeleteDeductionComponentRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var component = await dbContext.DeductionComponents
                                       .FirstOrDefaultAsync(
                                           c => c.Id == req.Id && c.OrganizationId == organizationId,
                                           ct);

        if (component == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion<DeductionComponent>(component, req.IfMatch);

        if (!component.IsUserConfigurable)
            throw new ApiException(409, "System-configured deduction components cannot be deleted.");

        dbContext.DeductionComponents.Remove(component);

        await dbContext.SaveChangesAsync(ct);

        await Send.NoContentAsync(ct);
    }
}