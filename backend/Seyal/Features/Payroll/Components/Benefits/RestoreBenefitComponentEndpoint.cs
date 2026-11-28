using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Benefits;

public class RestoreBenefitComponentRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class RestoreBenefitComponentEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<RestoreBenefitComponentRequest, BenefitComponentResponse, UpdateBenefitComponentMapper>
{
    public override void Configure()
    {
        Post("{id}/restore");
        Group<BenefitComponentGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
    }

    public override async Task HandleAsync(RestoreBenefitComponentRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var component = await dbContext.BenefitComponents
                                       .IgnoreQueryFilters(["SoftDelete"])
                                       .FirstOrDefaultAsync(
                                           c => c.Id == req.Id &&
                                                c.OrganizationId == organizationId &&
                                                c.DeletedAt != null,
                                           ct);

        if (component == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var activeDuplicateExists = await dbContext.BenefitComponents
                                                   .AnyAsync(
                                                       c => c.OrganizationId == organizationId &&
                                                            c.Id != req.Id &&
                                                            c.BenefitName.ToLower() == component.BenefitName.ToLower(),
                                                       ct);

        if (activeDuplicateExists)
        {
            throw new ApiException(
                409,
                "Cannot restore this component because another active benefit component with the same name already exists.");
        }

        dbContext.RequireVersion(component, req.IfMatch);

        component.DeletedAt = null;

        await dbContext.SaveChangesAsync(ct);

        await Send.OkAsync(Map.FromEntity(component), ct);
    }
}