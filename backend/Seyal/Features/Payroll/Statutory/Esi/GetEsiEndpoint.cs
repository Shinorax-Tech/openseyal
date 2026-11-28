using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Statutory.Esi;

public class GetEsiEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : EndpointWithoutRequest<EsiResponse>
{
    public override void Configure()
    {
        Get("esi");
        Group<StatutoryGroup>();
        Definition.AnyPermission(AppPermissions.PayrollRead, AppPermissions.PayrollManage);
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var esi = await dbContext.EsiConfigurations
                                 .AsNoTracking()
                                 .FirstOrDefaultAsync(e => e.OrganizationId == organizationId, ct);

        if (esi == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var response = new EsiResponse
        {
            DeletedAt = esi.DeletedAt,
            Id = esi.Id,
            RegistrationNumber = esi.RegistrationNumber,
            DeductionCycle = esi.DeductionCycle,
            EmployeeContributionRate = esi.EmployeeContributionRate,
            EmployerContributionRate = esi.EmployerContributionRate,
            IsIncludedInCtc = esi.IsIncludedInCtc,
            IsIncludedInSalaryStructure = esi.IsIncludedInSalaryStructure,
            CanEnableEmployerEsiInCtc = esi.CanEnableEmployerEsiInCtc,
            IsActive = esi.IsActive,
            ConcurrencyToken = esi.xmin.ToString()
        };

        await Send.OkAsync(response, ct);
    }
}