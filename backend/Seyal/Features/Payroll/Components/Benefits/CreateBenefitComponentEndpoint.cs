using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Benefits;

public class CreateBenefitComponentRequest
{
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
    public ComponentStatus Status { get; set; } = ComponentStatus.Active;
}

public class CreateBenefitComponentValidator : Validator<CreateBenefitComponentRequest>
{
    public CreateBenefitComponentValidator()
    {
        RuleFor(x => x.BenefitName).NotEmpty().MaximumLength(256);
        RuleFor(x => x.BenefitPlan).IsInEnum();
        RuleFor(x => x.BenefitCategory).IsInEnum();
        RuleFor(x => x.TaxExemptionSubType).IsInEnum();
        RuleFor(x => x.TaxExemptSection).IsInEnum();
        RuleFor(x => x.Status).IsInEnum();
    }
}

public class CreateBenefitComponentEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<CreateBenefitComponentRequest, BenefitComponentResponse>
{
    public override void Configure()
    {
        Description(b => b.ClearDefaultProduces(200).Produces<BenefitComponentResponse>(201));
        Post("");
        Group<BenefitComponentGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
        ClaimsAll("seyal_user_id", "organization_id");
    }

    public override async Task HandleAsync(CreateBenefitComponentRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var exists = await dbContext.BenefitComponents
                                    .AnyAsync(
                                        c => c.OrganizationId == organizationId &&
                                             c.BenefitName.ToLower() == req.BenefitName.ToLower(),
                                        ct);

        if (exists)
        {
            AddError(r => r.BenefitName, "A benefit component with this name already exists.");
            ThrowIfAnyErrors(409);
        }

        var component = new BenefitComponent
        {
            OrganizationId = currentUser.OrganizationId!.Value,
            BenefitName = req.BenefitName,
            BenefitPlan = req.BenefitPlan,
            BenefitCategory = req.BenefitCategory,
            IsPreTax = req.IsPreTax,
            IsOneTime = req.IsOneTime,
            IsProRata = req.IsProRata,
            IsSuperannuationBenefit = req.IsSuperannuationBenefit,
            IsIncludedInCtc = req.IsIncludedInCtc,
            IsIncludedInSalaryStructure = req.IsIncludedInSalaryStructure,
            TaxExemptionSubType = req.TaxExemptionSubType,
            TaxExemptSection = req.TaxExemptSection,
            CanAllowEmployerContribution = req.CanAllowEmployerContribution,
            CanAllowEmployeeContribution = req.CanAllowEmployeeContribution,
            Status = req.Status
        };

        dbContext.BenefitComponents.Add(component);
        await dbContext.SaveChangesAsync(ct);

        var responseDto = await dbContext.BenefitComponents.AsNoTracking()
                                         .Where(e => e.Id == component.Id)
                                         .Select(BenefitComponentResponse.Projection)
                                         .SingleAsync(ct);

        await Send.CreatedAtAsync<GetBenefitComponentEndpoint>(
            new { id = component.Id },
            responseDto,
            cancellation: ct);
    }
}