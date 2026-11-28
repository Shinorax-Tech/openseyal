using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Benefits;

public class UpdateBenefitComponentRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public string BenefitName { get; set; } = string.Empty;
    public BenefitPlan BenefitPlan { get; set; }
    public BenefitCategory BenefitCategory { get; set; }
    public bool IsPreTax { get; set; }
    public bool IsOneTime { get; set; }
    public bool IsProRata { get; set; }
    public bool IsSuperannuationBenefit { get; set; }
    public bool IsIncludedInCtc { get; set; }
    public bool IsIncludedInSalaryStructure { get; set; }
    public TaxExemptionSubType TaxExemptionSubType { get; set; }
    public TaxExemptSection TaxExemptSection { get; set; }
    public bool CanAllowEmployerContribution { get; set; }
    public bool CanAllowEmployeeContribution { get; set; }
    public ComponentStatus Status { get; set; }
}

public class UpdateBenefitComponentValidator : Validator<UpdateBenefitComponentRequest>
{
    public UpdateBenefitComponentValidator()
    {
        RuleFor(x => x.BenefitName).NotEmpty().MaximumLength(256);
        RuleFor(x => x.BenefitPlan).IsInEnum();
        RuleFor(x => x.BenefitCategory).IsInEnum();
        RuleFor(x => x.TaxExemptionSubType).IsInEnum();
        RuleFor(x => x.TaxExemptSection).IsInEnum();
        RuleFor(x => x.Status).IsInEnum();
    }
}

public class UpdateBenefitComponentEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<UpdateBenefitComponentRequest, BenefitComponentResponse, UpdateBenefitComponentMapper>
{
    public override void Configure()
    {
        Patch("{id}");
        Group<BenefitComponentGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
    }

    public override async Task HandleAsync(UpdateBenefitComponentRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var component = await dbContext.BenefitComponents
                                       .FirstOrDefaultAsync(
                                           c => c.Id == req.Id && c.OrganizationId == organizationId,
                                           ct);

        if (component == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion<BenefitComponent>(component, req.IfMatch);

        if (!string.Equals(req.BenefitName, component.BenefitName, StringComparison.CurrentCultureIgnoreCase))
        {
            var duplicateExists = await dbContext.BenefitComponents
                                                 .AnyAsync(
                                                     c => c.OrganizationId == organizationId &&
                                                          c.Id != req.Id &&
                                                          c.BenefitName.ToLower() == req.BenefitName.ToLower(),
                                                     ct);

            if (duplicateExists)
            {
                AddError(r => r.BenefitName, "Another benefit component with this name already exists.");
                ThrowIfAnyErrors(409);
            }
        }

        Map.UpdateEntity(req, component);

        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(component);
        await Send.OkAsync(response, ct);
    }
}

public sealed class
    UpdateBenefitComponentMapper : Mapper<UpdateBenefitComponentRequest, BenefitComponentResponse, BenefitComponent>
{
    public override BenefitComponent UpdateEntity(UpdateBenefitComponentRequest r, BenefitComponent component)
    {
        component.BenefitName = r.BenefitName;
        component.BenefitPlan = r.BenefitPlan;
        component.BenefitCategory = r.BenefitCategory;
        component.IsPreTax = r.IsPreTax;
        component.IsOneTime = r.IsOneTime;
        component.IsProRata = r.IsProRata;
        component.IsSuperannuationBenefit = r.IsSuperannuationBenefit;
        component.IsIncludedInCtc = r.IsIncludedInCtc;
        component.IsIncludedInSalaryStructure = r.IsIncludedInSalaryStructure;
        component.TaxExemptionSubType = r.TaxExemptionSubType;
        component.TaxExemptSection = r.TaxExemptSection;
        component.CanAllowEmployerContribution = r.CanAllowEmployerContribution;
        component.CanAllowEmployeeContribution = r.CanAllowEmployeeContribution;
        component.Status = r.Status;

        return component;
    }

    public override BenefitComponentResponse FromEntity(BenefitComponent e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            BenefitName = e.BenefitName,
            BenefitPlan = e.BenefitPlan,
            BenefitCategory = e.BenefitCategory,
            IsPreTax = e.IsPreTax,
            IsOneTime = e.IsOneTime,
            IsProRata = e.IsProRata,
            IsSuperannuationBenefit = e.IsSuperannuationBenefit,
            IsIncludedInCtc = e.IsIncludedInCtc,
            IsIncludedInSalaryStructure = e.IsIncludedInSalaryStructure,
            TaxExemptionSubType = e.TaxExemptionSubType,
            TaxExemptSection = e.TaxExemptSection,
            CanAllowEmployerContribution = e.CanAllowEmployerContribution,
            CanAllowEmployeeContribution = e.CanAllowEmployeeContribution,
            Status = e.Status,
            ConcurrencyToken = e.xmin.ToString()
        };
}