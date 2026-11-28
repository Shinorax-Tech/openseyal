using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class GetOnboardingCompensationOptionsRequest : GridifyQuery
{
    [QueryParam]
    public Guid BranchId { get; set; }

    [QueryParam]
    public Guid? DepartmentId { get; set; }

    [QueryParam]
    public PayslipLineItemType? ComponentType { get; set; }
}

public sealed class OnboardingCompensationComponent
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public PayslipLineItemType ComponentType { get; set; }
}

public sealed record ManualCompensationCategory(string Value, string Label);

public sealed class OnboardingCompensationOptionsResponse
{
    public bool PayrollAvailable { get; set; }
    public Paging<OnboardingCompensationComponent> Components { get; set; } = new() { Count = 0, Data = [] };

    public IReadOnlyList<ManualCompensationCategory> ManualCategories { get; set; } =
    [
        new("Earning", "Earning"), new("Deduction", "Deduction"), new("EmployerContribution", "Employer contribution")
    ];
}

// HR discovery is independent of payroll administration permissions; paid payroll capability is still respected.
public sealed class GetOnboardingCompensationOptionsEndpoint(AppDbContext db,
                                                             ICurrentUserService user)
    : Endpoint<GetOnboardingCompensationOptionsRequest, OnboardingCompensationOptionsResponse>
{
    public override void Configure()
    {
        Get("onboarding/compensation-options");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(GetOnboardingCompensationOptionsRequest req, CancellationToken ct)
    {
        if (req.BranchId == Guid.Empty ||
            req.DepartmentId == Guid.Empty ||
            (req.ComponentType.HasValue &&
             req.ComponentType is not (PayslipLineItemType.Earning or PayslipLineItemType.Deduction)))
            throw new ApiException(400, "Provide a branch and an optional earning/deduction category.");

        user.EnsureScope(AppPermissions.EmployeesManage, req.BranchId, req.DepartmentId);

        if (!await db.Branches.AnyAsync(x => x.Id == req.BranchId, ct))
            throw new ApiException(404, "Branch not found.");
        if (req.DepartmentId.HasValue &&
            !await db.Departments.AnyAsync(x => x.Id == req.DepartmentId && x.BranchId == req.BranchId, ct))
            throw new ApiException(400, "Department must belong to the selected branch.");

        var response = new OnboardingCompensationOptionsResponse
        {
            PayrollAvailable = true
        };

        if (response.PayrollAvailable)
        {
            var earnings = db.EarningComponents.AsNoTracking().Where(x => x.Status == ComponentStatus.Active)
                             .Select(x => new OnboardingCompensationComponent
                                 { Id = x.Id, Name = x.DisplayName, ComponentType = PayslipLineItemType.Earning });
            var deductions = db.DeductionComponents.AsNoTracking().Where(x => x.Status == ComponentStatus.Active)
                               .Select(x => new OnboardingCompensationComponent
                               {
                                   Id = x.Id, Name = x.DeductionName, ComponentType = PayslipLineItemType.Deduction
                               });
            response.Components = await earnings.Concat(deductions)
                                                .Where(x => !req.ComponentType.HasValue ||
                                                            x.ComponentType == req.ComponentType)
                                                .OrderBy(x => x.Name).GridifyAsync(req, ct);
        }
        await Send.OkAsync(response, ct);
    }
}