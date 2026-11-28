using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Benefits;

public class DeleteBenefitComponentRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Guid Id { get; set; }
}

public class DeleteBenefitComponentEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<DeleteBenefitComponentRequest>
{
    public override void Configure()
    {
        Delete("{id}");
        Group<BenefitComponentGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
    }

    public override async Task HandleAsync(DeleteBenefitComponentRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var component = await dbContext.BenefitComponents
                                       .FirstOrDefaultAsync(
                                           c => c.Id == req.Id && c.OrganizationId == organizationId,
                                           ct);

        if (component == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion<BenefitComponent>(component, req.IfMatch);

        dbContext.BenefitComponents.Remove(component);

        await dbContext.SaveChangesAsync(ct);

        await Send.NoContentAsync(ct);
    }
}