using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Deductions;

public class RestoreDeductionComponentRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class RestoreDeductionComponentEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<RestoreDeductionComponentRequest, DeductionComponentResponse, UpdateDeductionComponentMapper>
{
    public override void Configure()
    {
        Post("{id}/restore");
        Group<DeductionComponentGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
    }

    public override async Task HandleAsync(RestoreDeductionComponentRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var component = await dbContext.DeductionComponents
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

        var activeDuplicateExists = await dbContext.DeductionComponents
                                                   .AnyAsync(
                                                       c => c.OrganizationId == organizationId &&
                                                            c.Id != req.Id &&
                                                            c.DeductionName.ToLower() ==
                                                            component.DeductionName.ToLower(),
                                                       ct);

        if (activeDuplicateExists)
        {
            throw new ApiException(
                409,
                "Cannot restore this component because another active deduction component with the same name already exists.");
        }

        dbContext.RequireVersion(component, req.IfMatch);

        component.DeletedAt = null;

        await dbContext.SaveChangesAsync(ct);

        await Send.OkAsync(Map.FromEntity(component), ct);
    }
}