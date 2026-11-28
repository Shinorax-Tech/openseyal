using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Statutory.TaxDetails;

public class GetTaxDetailsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : EndpointWithoutRequest<TaxDetailsResponse>
{
    public override void Configure()
    {
        Get("tax-details");
        Group<StatutoryGroup>();
        Definition.AnyPermission(AppPermissions.PayrollRead, AppPermissions.PayrollManage);
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var details = await dbContext.OrganisationTaxDetails
                                     .AsNoTracking()
                                     .FirstOrDefaultAsync(d => d.OrganizationId == organizationId, ct);

        if (details == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var response = new TaxDetailsResponse
        {
            DeletedAt = details.DeletedAt,
            Id = details.Id,
            PanNumber = details.PanNumber,
            TanNumber = details.TanNumber,
            TdsCircle = details.TdsCircle,
            TaxPaymentFrequency = details.TaxPaymentFrequency,
            DeductorType = details.DeductorType,
            AuthorizedPersonName = details.AuthorizedPersonName,
            AuthorizedPersonFatherName = details.AuthorizedPersonFatherName,
            AuthorizedPersonDesignation = details.AuthorizedPersonDesignation,
            ConcurrencyToken = details.xmin.ToString()
        };

        await Send.OkAsync(response, ct);
    }
}