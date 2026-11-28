using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Earnings;

public class UpdateEarningComponentRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;
    public EarningType EarningType { get; set; }
    public ComponentValueType ValueType { get; set; }
    public bool IsFormulaBasedCalculationSupported { get; set; }
    public string[] FormulaBasedOn { get; set; } = [];
    public string CalculationFormula { get; set; } = string.Empty;
    public bool IsProRata { get; set; }
    public bool IsIncludedInCtc { get; set; }
    public bool IsIncludedInSalaryStructure { get; set; }
    public ComponentStatus Status { get; set; }
    public bool IsFbpComponent { get; set; }
    public bool IsVariable { get; set; }
    public bool IsIncludedInEpf { get; set; }
    public EpfInclusionType EpfInclusionType { get; set; }
    public bool IsIncludedInEsi { get; set; }
    public bool IsTaxable { get; set; }
    public bool ShowInPayslip { get; set; }
    public bool CanCalculateTaxWithoutProjection { get; set; }
    public bool IsOptIn { get; set; }
}

public class UpdateEarningComponentValidator : Validator<UpdateEarningComponentRequest>
{
    public UpdateEarningComponentValidator()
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

public class UpdateEarningComponentEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<UpdateEarningComponentRequest, EarningComponentResponse, UpdateEarningComponentMapper>
{
    public override void Configure()
    {
        Patch("{id}");
        Group<EarningComponentGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
    }

    public override async Task HandleAsync(UpdateEarningComponentRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var component = await dbContext.EarningComponents
                                       .FirstOrDefaultAsync(
                                           c => c.Id == req.Id && c.OrganizationId == organizationId,
                                           ct);

        if (component == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion<EarningComponent>(component, req.IfMatch);

        if (!string.Equals(req.DisplayName, component.DisplayName, StringComparison.CurrentCultureIgnoreCase))
        {
            var duplicateExists = await dbContext.EarningComponents
                                                 .AnyAsync(
                                                     c => c.OrganizationId == organizationId &&
                                                          c.Id != req.Id &&
                                                          c.DisplayName.ToLower() == req.DisplayName.ToLower(),
                                                     ct);

            if (duplicateExists)
            {
                AddError(r => r.DisplayName, "Another earning component with this display name already exists.");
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
    UpdateEarningComponentMapper : Mapper<UpdateEarningComponentRequest, EarningComponentResponse, EarningComponent>
{
    public override EarningComponent UpdateEntity(UpdateEarningComponentRequest r, EarningComponent component)
    {
        component.DisplayName = r.DisplayName;
        component.EarningType = r.EarningType;
        component.ValueType = r.ValueType;
        component.IsFormulaBasedCalculationSupported = r.IsFormulaBasedCalculationSupported;
        component.FormulaBasedOn = r.FormulaBasedOn;
        component.CalculationFormula = r.CalculationFormula;
        component.IsProRata = r.IsProRata;
        component.IsIncludedInCtc = r.IsIncludedInCtc;
        component.IsIncludedInSalaryStructure = r.IsIncludedInSalaryStructure;
        component.Status = r.Status;
        component.IsFbpComponent = r.IsFbpComponent;
        component.IsVariable = r.IsVariable;
        component.IsIncludedInEpf = r.IsIncludedInEpf;
        component.EpfInclusionType = r.EpfInclusionType;
        component.IsIncludedInEsi = r.IsIncludedInEsi;
        component.IsTaxable = r.IsTaxable;
        component.ShowInPayslip = r.ShowInPayslip;
        component.CanCalculateTaxWithoutProjection = r.CanCalculateTaxWithoutProjection;
        component.IsOptIn = r.IsOptIn;

        return component;
    }

    public override EarningComponentResponse FromEntity(EarningComponent e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            DisplayName = e.DisplayName,
            EarningType = e.EarningType,
            ValueType = e.ValueType,
            IsFormulaBasedCalculationSupported = e.IsFormulaBasedCalculationSupported,
            FormulaBasedOn = e.FormulaBasedOn,
            CalculationFormula = e.CalculationFormula,
            IsProRata = e.IsProRata,
            IsIncludedInCtc = e.IsIncludedInCtc,
            IsIncludedInSalaryStructure = e.IsIncludedInSalaryStructure,
            Status = e.Status,
            IsFbpComponent = e.IsFbpComponent,
            IsVariable = e.IsVariable,
            IsIncludedInEpf = e.IsIncludedInEpf,
            EpfInclusionType = e.EpfInclusionType,
            IsIncludedInEsi = e.IsIncludedInEsi,
            IsTaxable = e.IsTaxable,
            ShowInPayslip = e.ShowInPayslip,
            CanCalculateTaxWithoutProjection = e.CanCalculateTaxWithoutProjection,
            IsOptIn = e.IsOptIn,
            IsUserConfigurable = e.IsUserConfigurable,
            ConcurrencyToken = e.xmin.ToString()
        };
}