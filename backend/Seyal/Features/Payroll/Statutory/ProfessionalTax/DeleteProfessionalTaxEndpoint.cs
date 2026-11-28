using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Statutory;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Statutory.ProfessionalTax;

public class DeleteProfessionalTaxRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Guid Id { get; set; }
}

public class DeleteProfessionalTaxEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<DeleteProfessionalTaxRequest>
{
    public override void Configure()
    {
        Delete("pt/{id}");
        Group<StatutoryGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
    }

    public override async Task HandleAsync(DeleteProfessionalTaxRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var config = await dbContext.ProfessionalTaxConfigurations
                                    .FirstOrDefaultAsync(
                                        pt => pt.Id == req.Id && pt.OrganizationId == organizationId,
                                        ct);

        if (config == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion<ProfessionalTaxConfiguration>(config, req.IfMatch);

        dbContext.ProfessionalTaxConfigurations.Remove(config);

        await dbContext.SaveChangesAsync(ct);

        await Send.NoContentAsync(ct);
    }
}