using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Statutory;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Statutory.Epf;

public class UpsertEpfEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<UpsertEpfRequest, EpfResponse, UpsertEpfMapper>
{
    public override void Configure()
    {
        Put("epf");
        Group<StatutoryGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
    }

    public override async Task HandleAsync(UpsertEpfRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var existing = await dbContext.EpfConfigurations
                                      .FirstOrDefaultAsync(e => e.OrganizationId == organizationId, ct);

        if (existing != null)
            dbContext.RequireVersion<EpfConfiguration>(existing, req.IfMatch);
        else
        {
            existing = new() { OrganizationId = organizationId };
            dbContext.EpfConfigurations.Add(existing);
        }

        Map.UpdateEntity(req, existing);

        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(existing);

        await Send.OkAsync(response, ct);
    }
}

public sealed class UpsertEpfMapper : Mapper<UpsertEpfRequest, EpfResponse, EpfConfiguration>
{
    public override EpfConfiguration UpdateEntity(UpsertEpfRequest r, EpfConfiguration existing)
    {
        existing.RegistrationNumber = r.RegistrationNumber;
        existing.DeductionCycle = r.DeductionCycle;
        existing.ConsiderEarnedSalaryForEpf = r.ConsiderEarnedSalaryForEpf;
        existing.IsEmployeeRestrictedBasicEnabled = r.IsEmployeeRestrictedBasicEnabled;
        existing.IsEmployerRestrictedBasicEnabled = r.IsEmployerRestrictedBasicEnabled;
        existing.CanProRateRestrictedBasic = r.CanProRateRestrictedBasic;
        existing.CanOverrideRestrictedBasic = r.CanOverrideRestrictedBasic;
        existing.EpfEmployeeContributionRate = r.EpfEmployeeContributionRate;
        existing.EpfEmployerContributionRate = r.EpfEmployerContributionRate;
        existing.EpsEmployerContributionRate = r.EpsEmployerContributionRate;
        existing.EpsSeniorCategoryAge = r.EpsSeniorCategoryAge;
        existing.EpfEmployerContributionForSeniorCategoryRate = r.EpfEmployerContributionForSeniorCategoryRate;
        existing.EpsEmployerContributionForSeniorCategoryRate = r.EpsEmployerContributionForSeniorCategoryRate;
        existing.IsEmployerContributionIncludedCtc = r.IsEmployerContributionIncludedCtc;
        existing.IsEmployerContributionIncludedSalaryStructure = r.IsEmployerContributionIncludedSalaryStructure;
        existing.IsAdminChargesIncludedCtc = r.IsAdminChargesIncludedCtc;
        existing.IsAdminChargesIncludedSalaryStructure = r.IsAdminChargesIncludedSalaryStructure;
        existing.EpfAdminChargesEmployerContributionRate = r.EpfAdminChargesEmployerContributionRate;
        existing.IsEdliIncludedCtc = r.IsEdliIncludedCtc;
        existing.IsEdliIncludedSalaryStructure = r.IsEdliIncludedSalaryStructure;
        existing.EdliEmployerContributionRate = r.EdliEmployerContributionRate;
        existing.CanEnableEdliPfAdminChargesInCtc = r.CanEnableEdliPfAdminChargesInCtc;
        existing.CanEnableEdliPfAdminChargesInSalaryStructure = r.CanEnableEdliPfAdminChargesInSalaryStructure;
        existing.IsSubsidyApplicableForBothContributions = r.IsSubsidyApplicableForBothContributions;
        existing.IsEligibleForAbryScheme = r.IsEligibleForAbryScheme;
        existing.IsActive = r.IsActive;

        return existing;
    }

    public override EpfResponse FromEntity(EpfConfiguration existing)
        => new()
        {
            DeletedAt = existing.DeletedAt,
            Id = existing.Id,
            RegistrationNumber = existing.RegistrationNumber,
            DeductionCycle = existing.DeductionCycle,
            ConsiderEarnedSalaryForEpf = existing.ConsiderEarnedSalaryForEpf,
            IsEmployeeRestrictedBasicEnabled = existing.IsEmployeeRestrictedBasicEnabled,
            IsEmployerRestrictedBasicEnabled = existing.IsEmployerRestrictedBasicEnabled,
            CanProRateRestrictedBasic = existing.CanProRateRestrictedBasic,
            CanOverrideRestrictedBasic = existing.CanOverrideRestrictedBasic,
            EpfEmployeeContributionRate = existing.EpfEmployeeContributionRate,
            EpfEmployerContributionRate = existing.EpfEmployerContributionRate,
            EpsEmployerContributionRate = existing.EpsEmployerContributionRate,
            EpsSeniorCategoryAge = existing.EpsSeniorCategoryAge,
            EpfEmployerContributionForSeniorCategoryRate = existing.EpfEmployerContributionForSeniorCategoryRate,
            EpsEmployerContributionForSeniorCategoryRate = existing.EpsEmployerContributionForSeniorCategoryRate,
            IsEmployerContributionIncludedCtc = existing.IsEmployerContributionIncludedCtc,
            IsEmployerContributionIncludedSalaryStructure = existing.IsEmployerContributionIncludedSalaryStructure,
            IsAdminChargesIncludedCtc = existing.IsAdminChargesIncludedCtc,
            IsAdminChargesIncludedSalaryStructure = existing.IsAdminChargesIncludedSalaryStructure,
            EpfAdminChargesEmployerContributionRate = existing.EpfAdminChargesEmployerContributionRate,
            IsEdliIncludedCtc = existing.IsEdliIncludedCtc,
            IsEdliIncludedSalaryStructure = existing.IsEdliIncludedSalaryStructure,
            EdliEmployerContributionRate = existing.EdliEmployerContributionRate,
            CanEnableEdliPfAdminChargesInCtc = existing.CanEnableEdliPfAdminChargesInCtc,
            CanEnableEdliPfAdminChargesInSalaryStructure = existing.CanEnableEdliPfAdminChargesInSalaryStructure,
            IsSubsidyApplicableForBothContributions = existing.IsSubsidyApplicableForBothContributions,
            IsEligibleForAbryScheme = existing.IsEligibleForAbryScheme,
            IsActive = existing.IsActive,
            ConcurrencyToken = existing.xmin.ToString()
        };
}