using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Statutory;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Statutory.ProfessionalTax;

public class CreateProfessionalTaxEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<CreateProfessionalTaxRequest, ProfessionalTaxResponse, CreateProfessionalTaxMapper>
{
    public override void Configure()
    {
        Post("pt");
        Group<StatutoryGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
    }

    public override async Task HandleAsync(CreateProfessionalTaxRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var stateExists = await dbContext.ProfessionalTaxConfigurations
                                         .AnyAsync(
                                             pt => pt.OrganizationId == organizationId &&
                                                   pt.State.ToLower() == req.State.ToLower(),
                                             ct);

        if (stateExists)
        {
            AddError(r => r.State, "A Professional Tax configuration already exists for this state.");
            ThrowIfAnyErrors(409);
        }

        var config = Map.ToEntity(req, organizationId);

        dbContext.ProfessionalTaxConfigurations.Add(config);
        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(config);

        await Send.CreatedAtAsync<GetProfessionalTaxEndpoint>(new { id = config.Id }, response, cancellation: ct);
    }
}

public sealed class
    CreateProfessionalTaxMapper : Mapper<CreateProfessionalTaxRequest, ProfessionalTaxResponse,
    ProfessionalTaxConfiguration>
{
    public ProfessionalTaxConfiguration ToEntity(CreateProfessionalTaxRequest r, Guid organizationId)
    {
        return new()
        {
            OrganizationId = organizationId,
            LocationName = r.LocationName,
            State = r.State,
            StateCode = r.StateCode,
            PtNumber = r.PtNumber,
            IsProfessionalTaxSupported = r.IsProfessionalTaxSupported,
            TaxConfigurationFrequency = r.TaxConfigurationFrequency,
            GrossSalaryConfigurationFrequency = r.GrossSalaryConfigurationFrequency,
            Slabs = r.Slabs.Select(s => new ProfessionalTaxSlab
            {
                StartAmount = s.StartAmount,
                EndAmount = s.EndAmount,
                PayAmount = s.PayAmount,
                IsFemaleExempted = s.IsFemaleExempted,
                DeductionMonths = s.DeductionMonths
            }).ToList()
        };
    }

    public override ProfessionalTaxResponse FromEntity(ProfessionalTaxConfiguration config)
    {
        return new()
        {
            DeletedAt = config.DeletedAt,
            Id = config.Id,
            LocationName = config.LocationName,
            State = config.State,
            StateCode = config.StateCode,
            PtNumber = config.PtNumber,
            IsProfessionalTaxSupported = config.IsProfessionalTaxSupported,
            TaxConfigurationFrequency = config.TaxConfigurationFrequency,
            GrossSalaryConfigurationFrequency = config.GrossSalaryConfigurationFrequency,
            Slabs = config.Slabs.Select(s => new ProfessionalTaxSlabDto
            {
                DeletedAt = s.DeletedAt,
                StartAmount = s.StartAmount,
                EndAmount = s.EndAmount,
                PayAmount = s.PayAmount,
                IsFemaleExempted = s.IsFemaleExempted,
                DeductionMonths = s.DeductionMonths
            }).ToList(),
            ConcurrencyToken = config.xmin.ToString()
        };
    }
}