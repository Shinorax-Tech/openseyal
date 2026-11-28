using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Statutory;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Statutory.Esi;

public class UpsertEsiEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<UpsertEsiRequest, EsiResponse, UpsertEsiMapper>
{
    public override void Configure()
    {
        Put("esi");
        Group<StatutoryGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
    }

    public override async Task HandleAsync(UpsertEsiRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var existing = await dbContext.EsiConfigurations
                                      .FirstOrDefaultAsync(e => e.OrganizationId == organizationId, ct);

        if (existing != null)
            dbContext.RequireVersion<EsiConfiguration>(existing, req.IfMatch);
        else
        {
            existing = new() { OrganizationId = organizationId };
            dbContext.EsiConfigurations.Add(existing);
        }

        Map.UpdateEntity(req, existing);

        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(existing);

        await Send.OkAsync(response, ct);
    }
}

public sealed class UpsertEsiMapper : Mapper<UpsertEsiRequest, EsiResponse, EsiConfiguration>
{
    public override EsiConfiguration UpdateEntity(UpsertEsiRequest r, EsiConfiguration existing)
    {
        existing.RegistrationNumber = r.RegistrationNumber;
        existing.DeductionCycle = r.DeductionCycle;
        existing.EmployeeContributionRate = r.EmployeeContributionRate;
        existing.EmployerContributionRate = r.EmployerContributionRate;
        existing.IsIncludedInCtc = r.IsIncludedInCtc;
        existing.IsIncludedInSalaryStructure = r.IsIncludedInSalaryStructure;
        existing.CanEnableEmployerEsiInCtc = r.CanEnableEmployerEsiInCtc;
        existing.IsActive = r.IsActive;

        return existing;
    }

    public override EsiResponse FromEntity(EsiConfiguration existing)
        => new()
        {
            DeletedAt = existing.DeletedAt,
            Id = existing.Id,
            RegistrationNumber = existing.RegistrationNumber,
            DeductionCycle = existing.DeductionCycle,
            EmployeeContributionRate = existing.EmployeeContributionRate,
            EmployerContributionRate = existing.EmployerContributionRate,
            IsIncludedInCtc = existing.IsIncludedInCtc,
            IsIncludedInSalaryStructure = existing.IsIncludedInSalaryStructure,
            CanEnableEmployerEsiInCtc = existing.CanEnableEmployerEsiInCtc,
            IsActive = existing.IsActive,
            ConcurrencyToken = existing.xmin.ToString()
        };
}