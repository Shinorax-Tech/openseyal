using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Statutory.Epf;

public class GetEpfEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : EndpointWithoutRequest<EpfResponse>
{
    public override void Configure()
    {
        Get("epf");
        Group<StatutoryGroup>();
        Definition.AnyPermission(AppPermissions.PayrollRead, AppPermissions.PayrollManage);
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var epf = await dbContext.EpfConfigurations
                                 .AsNoTracking()
                                 .FirstOrDefaultAsync(e => e.OrganizationId == organizationId, ct);

        if (epf == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var response = new EpfResponse
        {
            DeletedAt = epf.DeletedAt,
            Id = epf.Id,
            RegistrationNumber = epf.RegistrationNumber,
            DeductionCycle = epf.DeductionCycle,
            ConsiderEarnedSalaryForEpf = epf.ConsiderEarnedSalaryForEpf,
            IsEmployeeRestrictedBasicEnabled = epf.IsEmployeeRestrictedBasicEnabled,
            IsEmployerRestrictedBasicEnabled = epf.IsEmployerRestrictedBasicEnabled,
            CanProRateRestrictedBasic = epf.CanProRateRestrictedBasic,
            CanOverrideRestrictedBasic = epf.CanOverrideRestrictedBasic,
            EpfEmployeeContributionRate = epf.EpfEmployeeContributionRate,
            EpfEmployerContributionRate = epf.EpfEmployerContributionRate,
            EpsEmployerContributionRate = epf.EpsEmployerContributionRate,
            EpsSeniorCategoryAge = epf.EpsSeniorCategoryAge,
            EpfEmployerContributionForSeniorCategoryRate = epf.EpfEmployerContributionForSeniorCategoryRate,
            EpsEmployerContributionForSeniorCategoryRate = epf.EpsEmployerContributionForSeniorCategoryRate,
            IsEmployerContributionIncludedCtc = epf.IsEmployerContributionIncludedCtc,
            IsEmployerContributionIncludedSalaryStructure = epf.IsEmployerContributionIncludedSalaryStructure,
            IsAdminChargesIncludedCtc = epf.IsAdminChargesIncludedCtc,
            IsAdminChargesIncludedSalaryStructure = epf.IsAdminChargesIncludedSalaryStructure,
            EpfAdminChargesEmployerContributionRate = epf.EpfAdminChargesEmployerContributionRate,
            IsEdliIncludedCtc = epf.IsEdliIncludedCtc,
            IsEdliIncludedSalaryStructure = epf.IsEdliIncludedSalaryStructure,
            EdliEmployerContributionRate = epf.EdliEmployerContributionRate,
            CanEnableEdliPfAdminChargesInCtc = epf.CanEnableEdliPfAdminChargesInCtc,
            CanEnableEdliPfAdminChargesInSalaryStructure = epf.CanEnableEdliPfAdminChargesInSalaryStructure,
            IsSubsidyApplicableForBothContributions = epf.IsSubsidyApplicableForBothContributions,
            IsEligibleForAbryScheme = epf.IsEligibleForAbryScheme,
            IsActive = epf.IsActive,
            ConcurrencyToken = epf.xmin.ToString()
        };

        await Send.OkAsync(response, ct);
    }
}