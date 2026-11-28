using System.Linq.Expressions;
using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;

namespace Seyal.Features.Payroll.FbpDeclarations;

public class FbpAllocationDto
{
    public Guid ReimbursementComponentId { get; set; }
    public string? ReimbursementComponentName { get; set; }
    public decimal DeclaredAmount { get; set; }
    public decimal ApprovedAmount { get; set; }
}

internal static class FbpResponseNames
{
    public static async Task PopulateAsync(AppDbContext db,
                                           IEnumerable<FbpDeclarationResponse> responses,
                                           CancellationToken ct)
    {
        var allocations = responses.SelectMany(r => r.Allocations).ToList();
        var ids = allocations.Select(a => a.ReimbursementComponentId).Distinct().ToArray();
        var names = await db.ReimbursementComponents.IgnoreQueryFilters(["SoftDelete"])
                            .Where(c => ids.Contains(c.Id))
                            .ToDictionaryAsync(c => c.Id, c => c.DisplayName, ct);
        foreach (var allocation in allocations)
            allocation.ReimbursementComponentName = names.GetValueOrDefault(allocation.ReimbursementComponentId);
    }
}

[ApiResource("EmployeeFbpDeclarations")]
public class FbpDeclarationResponse
{
    public static Expression<Func<EmployeeFbpDeclaration, FbpDeclarationResponse>> Projection { get; } = e => new()
    {
        DeletedAt = e.DeletedAt,
        Id = e.Id,
        EmployeeId = e.EmployeeId,
        EmployeeCode = e.Employee.EmployeeCode,
        EmployeeName = e.Employee.User.FirstName + " " + e.Employee.User.LastName,
        BranchId = e.BranchId,
        BranchName = e.BranchName,
        DepartmentId = e.DepartmentId,
        DepartmentName = e.DepartmentName,
        FiscalYear = e.FiscalPeriod.StartDate.Year + "-" + e.FiscalPeriod.EndDate.Year,
        Status = e.Status,
        RejectionReason = e.RejectionReason,
        TotalFbpPool = e.TotalFbpPool,
        TotalAllocated = e.TotalAllocated,
        Allocations = MapAllocations(e.Allocations),
        ConcurrencyToken = e.xmin.ToString()
    };

    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string? EmployeeCode { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public string FiscalYear { get; set; } = string.Empty;
    public FbpDeclarationStatus Status { get; set; }
    public string? RejectionReason { get; set; }
    public decimal TotalFbpPool { get; set; }
    public decimal TotalAllocated { get; set; }
    public List<FbpAllocationDto> Allocations { get; set; } = [];

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;

    // Converted JSON lists are materialized by EF; map them only in the final projection.
    private static List<FbpAllocationDto> MapAllocations(List<FbpAllocationSnapshot> items)
        => items.Select(a => new FbpAllocationDto
        {
            ReimbursementComponentId = a.ReimbursementComponentId,
            DeclaredAmount = a.DeclaredAmount,
            ApprovedAmount = a.ApprovedAmount
        }).ToList();
}

public class CreateMyFbpDeclarationRequest
{
    public string FiscalYear { get; set; } = string.Empty;
    public decimal TotalFbpPool { get; set; }
    public FbpDeclarationStatus Status { get; set; } = FbpDeclarationStatus.Submitted;
    public List<FbpAllocationDto> Allocations { get; set; } = [];
}

public class UpdateMyFbpDeclarationRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public FbpDeclarationStatus Status { get; set; }
    public decimal TotalFbpPool { get; set; }
    public List<FbpAllocationDto> Allocations { get; set; } = [];
}

public class FbpAllocationOverrideDto
{
    public Guid ReimbursementComponentId { get; set; }
    public decimal ApprovedAmount { get; set; }
}

public class ApproveFbpDeclarationRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public List<FbpAllocationOverrideDto> Allocations { get; set; } = [];
}

internal static class FbpAmounts
{
    internal static bool IsValid(decimal amount)
        => amount is >= 0m and <= 9999999999999999.99m && decimal.Round(amount, 2) == amount;

    internal static bool HasUniqueComponents(IEnumerable<Guid> componentIds)
    {
        var seen = new HashSet<Guid>();

        return componentIds.All(seen.Add);
    }

    internal static bool FitsPool(List<FbpAllocationDto> allocations, decimal pool)
    {
        foreach (var allocation in allocations)
        {
            if (allocation.DeclaredAmount > pool)
                return false;

            pool -= allocation.DeclaredAmount;
        }

        return true;
    }
}

public class FbpAllocationValidator : Validator<FbpAllocationDto>
{
    public FbpAllocationValidator()
    {
        RuleFor(x => x.ReimbursementComponentId).NotEmpty();
        RuleFor(x => x.DeclaredAmount).Must(FbpAmounts.IsValid)
                                      .WithMessage("Enter a valid non-negative currency amount.");
    }
}

public class CreateMyFbpDeclarationValidator : Validator<CreateMyFbpDeclarationRequest>
{
    public CreateMyFbpDeclarationValidator()
    {
        RuleFor(x => x.FiscalYear).Matches(@"^(FY)?\d{2,4}-\d{2,4}$")
                                  .WithMessage("Fiscal year must be in format YYYY-YYYY, YYYY-YY, or FYXX-YY.");
        RuleFor(x => x.TotalFbpPool).Must(FbpAmounts.IsValid)
                                    .WithMessage("Enter a valid non-negative currency amount.");
        RuleFor(x => x.Status).Must(s => s is FbpDeclarationStatus.Draft or FbpDeclarationStatus.Submitted)
                              .WithMessage("Initial status must be Draft or Submitted.");
        RuleFor(x => x.Allocations).Cascade(CascadeMode.Stop)
                                   .NotNull()
                                   .Must(items => FbpAmounts.HasUniqueComponents(
                                       items.Select(a => a.ReimbursementComponentId)))
                                   .WithMessage("Each component can be allocated only once.")
                                   .Must((request, items) => !FbpAmounts.IsValid(request.TotalFbpPool) ||
                                                             items.Any(a => !FbpAmounts.IsValid(a.DeclaredAmount)) ||
                                                             FbpAmounts.FitsPool(items, request.TotalFbpPool))
                                   .WithMessage("Total allocated amount cannot exceed the Total FBP Pool.");
        RuleForEach(x => x.Allocations).SetValidator(new FbpAllocationValidator());
    }
}

public class UpdateMyFbpDeclarationValidator : Validator<UpdateMyFbpDeclarationRequest>
{
    public UpdateMyFbpDeclarationValidator()
    {
        RuleFor(x => x.TotalFbpPool).Must(FbpAmounts.IsValid)
                                    .WithMessage("Enter a valid non-negative currency amount.");
        RuleFor(x => x.Status).Must(s => s is FbpDeclarationStatus.Draft or FbpDeclarationStatus.Submitted)
                              .WithMessage("Status can only be set to Draft or Submitted.");
        RuleFor(x => x.Allocations).Cascade(CascadeMode.Stop)
                                   .NotNull()
                                   .Must(items => FbpAmounts.HasUniqueComponents(
                                       items.Select(a => a.ReimbursementComponentId)))
                                   .WithMessage("Each component can be allocated only once.")
                                   .Must((request, items) => !FbpAmounts.IsValid(request.TotalFbpPool) ||
                                                             items.Any(a => !FbpAmounts.IsValid(a.DeclaredAmount)) ||
                                                             FbpAmounts.FitsPool(items, request.TotalFbpPool))
                                   .WithMessage("Total allocated amount cannot exceed the Total FBP Pool.");
        RuleForEach(x => x.Allocations).SetValidator(new FbpAllocationValidator());
    }
}