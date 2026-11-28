using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Statutory.ProfessionalTax;

public class GetProfessionalTaxesRequest : GridifyQuery { }

public class GetProfessionalTaxesEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetProfessionalTaxesRequest, Paging<ProfessionalTaxResponse>>
{
    public override void Configure()
    {
        Get("pt");
        Group<StatutoryGroup>();
        Definition.AnyPermission(AppPermissions.PayrollRead, AppPermissions.PayrollManage);
    }

    public override async Task HandleAsync(GetProfessionalTaxesRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var query = dbContext.ProfessionalTaxConfigurations
                             .AsNoTracking()
                             .Where(pt => pt.OrganizationId == organizationId);

        var result = await query
                           .Select(pt => new ProfessionalTaxResponse
                           {
                               DeletedAt = pt.DeletedAt,
                               Id = pt.Id,
                               LocationName = pt.LocationName,
                               State = pt.State,
                               StateCode = pt.StateCode,
                               PtNumber = pt.PtNumber,
                               IsProfessionalTaxSupported = pt.IsProfessionalTaxSupported,
                               TaxConfigurationFrequency = pt.TaxConfigurationFrequency,
                               GrossSalaryConfigurationFrequency = pt.GrossSalaryConfigurationFrequency,
                               Slabs = new(),
                               ConcurrencyToken = pt.xmin.ToString()
                           })
                           .GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}