using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Statutory;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Statutory.LabourWelfareFund;

public class DeleteLwfRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Guid Id { get; set; }
}

public class DeleteLwfEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<DeleteLwfRequest>
{
    public override void Configure()
    {
        Delete("lwf/{id}");
        Group<StatutoryGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
    }

    public override async Task HandleAsync(DeleteLwfRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var config = await dbContext.LabourWelfareFundConfigurations
                                    .FirstOrDefaultAsync(l => l.Id == req.Id && l.OrganizationId == organizationId, ct);

        if (config == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion<LabourWelfareFundConfiguration>(config, req.IfMatch);

        dbContext.LabourWelfareFundConfigurations.Remove(config);

        await dbContext.SaveChangesAsync(ct);

        await Send.NoContentAsync(ct);
    }
}