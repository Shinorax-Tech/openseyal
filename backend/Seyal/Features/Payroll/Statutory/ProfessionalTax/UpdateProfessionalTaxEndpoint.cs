using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Statutory;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Statutory.ProfessionalTax;

public class UpdateProfessionalTaxEndpoint(AppDbContext dbContext,
                                           ICurrentUserService currentUser,
                                           TimeProvider timeProvider)
    : Endpoint<UpdateProfessionalTaxRequest, ProfessionalTaxResponse, UpdateProfessionalTaxMapper>
{
    public override void Configure()
    {
        Put("pt/{id}");
        Group<StatutoryGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
    }

    public override async Task HandleAsync(UpdateProfessionalTaxRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        // Fetch the config WITHOUT including slabs to avoid tracking them for deletion.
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

        if (!string.Equals(config.State, req.State, StringComparison.CurrentCultureIgnoreCase))
        {
            var stateExists = await dbContext.ProfessionalTaxConfigurations
                                             .AnyAsync(
                                                 pt => pt.OrganizationId == organizationId &&
                                                       pt.Id != req.Id &&
                                                       pt.State.ToLower() == req.State.ToLower(),
                                                 ct);

            if (stateExists)
            {
                AddError(r => r.State, "A Professional Tax configuration already exists for this state.");
                ThrowIfAnyErrors(409);
            }
        }

        // Parent Updates
        Map.UpdateEntity(req, config);

        // HACKS: Direct bulk soft-delete of old slabs.
        var now = timeProvider.GetUtcNow().UtcDateTime;
        await dbContext.ProfessionalTaxSlabs
                       .Where(s => s.ProfessionalTaxConfigurationId == config.Id)
                       .ExecuteUpdateAsync(
                           s => s
                                .SetProperty(p => p.DeletedAt, now)
                                .SetProperty(p => p.UpdatedAt, now),
                           ct);
        var newSlabs = Map.MapSlabs(req, config.Id);

        dbContext.ProfessionalTaxSlabs.AddRange(newSlabs);

        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(config);
        response.Slabs = req.Slabs;
        await Send.OkAsync(response, ct);
    }
}

public sealed class
    UpdateProfessionalTaxMapper : Mapper<UpdateProfessionalTaxRequest, ProfessionalTaxResponse,
    ProfessionalTaxConfiguration>
{
    public override ProfessionalTaxConfiguration UpdateEntity(UpdateProfessionalTaxRequest r,
                                                              ProfessionalTaxConfiguration config)
    {
        config.LocationName = r.LocationName;
        config.State = r.State;
        config.StateCode = r.StateCode;
        config.PtNumber = r.PtNumber;
        config.IsProfessionalTaxSupported = r.IsProfessionalTaxSupported;
        config.TaxConfigurationFrequency = r.TaxConfigurationFrequency;
        config.GrossSalaryConfigurationFrequency = r.GrossSalaryConfigurationFrequency;

        return config;
    }

    public List<ProfessionalTaxSlab> MapSlabs(UpdateProfessionalTaxRequest r, Guid configId)
    {
        return r.Slabs.Select(s => new ProfessionalTaxSlab
        {
            ProfessionalTaxConfigurationId = configId,
            StartAmount = s.StartAmount,
            EndAmount = s.EndAmount,
            PayAmount = s.PayAmount,
            IsFemaleExempted = s.IsFemaleExempted,
            DeductionMonths = s.DeductionMonths
        }).ToList();
    }

    public override ProfessionalTaxResponse FromEntity(ProfessionalTaxConfiguration e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            LocationName = e.LocationName,
            State = e.State,
            StateCode = e.StateCode,
            PtNumber = e.PtNumber,
            IsProfessionalTaxSupported = e.IsProfessionalTaxSupported,
            TaxConfigurationFrequency = e.TaxConfigurationFrequency,
            GrossSalaryConfigurationFrequency = e.GrossSalaryConfigurationFrequency,
            Slabs = e.Slabs.Select(s => new ProfessionalTaxSlabDto
            {
                DeletedAt = s.DeletedAt,
                StartAmount = s.StartAmount,
                EndAmount = s.EndAmount,
                PayAmount = s.PayAmount,
                IsFemaleExempted = s.IsFemaleExempted,
                DeductionMonths = s.DeductionMonths
            }).ToList(),
            ConcurrencyToken = e.xmin.ToString()
        };
}