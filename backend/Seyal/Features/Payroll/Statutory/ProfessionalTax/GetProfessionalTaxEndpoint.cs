using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Statutory.ProfessionalTax;

public class GetProfessionalTaxRequest
{
    public Guid Id { get; set; }
}

public class GetProfessionalTaxEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetProfessionalTaxRequest, ProfessionalTaxResponse>
{
    public override void Configure()
    {
        Get("pt/{id}");
        Group<StatutoryGroup>();
        Definition.AnyPermission(AppPermissions.PayrollRead, AppPermissions.PayrollManage);
    }

    public override async Task HandleAsync(GetProfessionalTaxRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var config = await dbContext.ProfessionalTaxConfigurations
                                    .AsNoTracking()
                                    .Include(pt => pt.Slabs)
                                    .Where(pt => pt.Id == req.Id && pt.OrganizationId == organizationId)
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
                                        Slabs = pt.Slabs.Select(s => new ProfessionalTaxSlabDto
                                        {
                                            DeletedAt = s.DeletedAt,
                                            StartAmount = s.StartAmount,
                                            EndAmount = s.EndAmount,
                                            PayAmount = s.PayAmount,
                                            IsFemaleExempted = s.IsFemaleExempted,
                                            DeductionMonths = s.DeductionMonths
                                        }).ToList(),
                                        ConcurrencyToken = pt.xmin.ToString()
                                    })
                                    .FirstOrDefaultAsync(ct);

        if (config == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(config, ct);
    }
}