using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Earnings;

public class CreateEarningComponentRequest
{
    public string DisplayName { get; set; } = string.Empty;
    public EarningType EarningType { get; set; }
    public ComponentValueType ValueType { get; set; }
    public bool IsFormulaBasedCalculationSupported { get; set; }
    public string[] FormulaBasedOn { get; set; } = [];
    public string CalculationFormula { get; set; } = string.Empty;
    public bool IsProRata { get; set; }
    public bool IsIncludedInCtc { get; set; }
    public bool IsIncludedInSalaryStructure { get; set; }
    public ComponentStatus Status { get; set; } = ComponentStatus.Active;
    public bool IsFbpComponent { get; set; }
    public bool IsVariable { get; set; }
    public bool IsIncludedInEpf { get; set; }
    public EpfInclusionType EpfInclusionType { get; set; }
    public bool IsIncludedInEsi { get; set; }
    public bool IsTaxable { get; set; }
    public bool ShowInPayslip { get; set; }
    public bool CanCalculateTaxWithoutProjection { get; set; }
    public bool IsOptIn { get; set; }
    public bool IsUserConfigurable { get; set; } = true;
}

public class CreateEarningComponentValidator : Validator<CreateEarningComponentRequest>
{
    public CreateEarningComponentValidator()
    {
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(256);
        RuleFor(x => x.EarningType).IsInEnum();
        RuleFor(x => x.ValueType).IsInEnum();
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.EpfInclusionType).IsInEnum();

        RuleFor(x => x.CalculationFormula)
            .NotEmpty()
            .When(x => x.IsFormulaBasedCalculationSupported)
            .WithMessage("CalculationFormula is required when IsFormulaBasedCalculationSupported is true.");
    }
}

public class CreateEarningComponentEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<CreateEarningComponentRequest, EarningComponentResponse>
{
    public override void Configure()
    {
        Description(b => b.ClearDefaultProduces(200).Produces<EarningComponentResponse>(201));
        Post("");
        Group<EarningComponentGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
        ClaimsAll("seyal_user_id", "organization_id");
    }

    public override async Task HandleAsync(CreateEarningComponentRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var exists = await dbContext.EarningComponents
                                    .AnyAsync(
                                        c => c.OrganizationId == organizationId &&
                                             c.DisplayName.ToLower() == req.DisplayName.ToLower(),
                                        ct);

        if (exists)
        {
            AddError(r => r.DisplayName, "An earning component with this display name already exists.");
            ThrowIfAnyErrors(409);
        }

        var component = new EarningComponent
        {
            OrganizationId = currentUser.OrganizationId!.Value,
            DisplayName = req.DisplayName,
            EarningType = req.EarningType,
            ValueType = req.ValueType,
            IsFormulaBasedCalculationSupported = req.IsFormulaBasedCalculationSupported,
            FormulaBasedOn = req.FormulaBasedOn,
            CalculationFormula = req.CalculationFormula,
            IsProRata = req.IsProRata,
            IsIncludedInCtc = req.IsIncludedInCtc,
            IsIncludedInSalaryStructure = req.IsIncludedInSalaryStructure,
            Status = req.Status,
            IsFbpComponent = req.IsFbpComponent,
            IsVariable = req.IsVariable,
            IsIncludedInEpf = req.IsIncludedInEpf,
            EpfInclusionType = req.EpfInclusionType,
            IsIncludedInEsi = req.IsIncludedInEsi,
            IsTaxable = req.IsTaxable,
            ShowInPayslip = req.ShowInPayslip,
            CanCalculateTaxWithoutProjection = req.CanCalculateTaxWithoutProjection,
            IsOptIn = req.IsOptIn,
            IsUserConfigurable = req.IsUserConfigurable
        };

        dbContext.EarningComponents.Add(component);
        await dbContext.SaveChangesAsync(ct);

        var responseDto = await dbContext.EarningComponents.AsNoTracking()
                                         .Where(e => e.Id == component.Id)
                                         .Select(EarningComponentResponse.Projection)
                                         .SingleAsync(ct);

        await Send.CreatedAtAsync<GetEarningComponentEndpoint>(
            new { id = component.Id },
            responseDto,
            cancellation: ct);
    }
}