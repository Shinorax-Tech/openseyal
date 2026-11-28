using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Earnings;

public class DeleteEarningComponentRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Guid Id { get; set; }
}

public class DeleteEarningComponentEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<DeleteEarningComponentRequest>
{
    public override void Configure()
    {
        Delete("{id}");
        Group<EarningComponentGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
    }

    public override async Task HandleAsync(DeleteEarningComponentRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var component = await dbContext.EarningComponents
                                       .FirstOrDefaultAsync(
                                           c => c.Id == req.Id && c.OrganizationId == organizationId,
                                           ct);

        if (component == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion<EarningComponent>(component, req.IfMatch);

        if (!component.IsUserConfigurable)
            throw new ApiException(409, "System-configured components cannot be deleted.");

        dbContext.EarningComponents.Remove(component);

        await dbContext.SaveChangesAsync(ct);

        await Send.NoContentAsync(ct);
    }
}