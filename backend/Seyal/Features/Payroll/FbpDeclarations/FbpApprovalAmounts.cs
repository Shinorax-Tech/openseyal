using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;

namespace Seyal.Features.Payroll.FbpDeclarations;

internal static class FbpApprovalAmounts
{
    internal static bool TryResolve(EmployeeFbpDeclaration declaration,
                                    List<FbpAllocationOverrideDto> overrides,
                                    decimal payrollLimit,
                                    out List<FbpAllocationSnapshot> allocations,
                                    out string error)
    {
        allocations = [];

        if (!FbpAmounts.HasUniqueComponents(overrides.Select(a => a.ReimbursementComponentId)))
        {
            error = "Provide at most one override per declared component.";

            return false;
        }

        if (!FbpAmounts.HasUniqueComponents(declaration.Allocations.Select(a => a.ReimbursementComponentId)))
        {
            error = "The declaration contains duplicate components.";

            return false;
        }

        var overridesById = overrides.ToDictionary(a => a.ReimbursementComponentId, a => a.ApprovedAmount);
        var remaining = Math.Min(declaration.TotalFbpPool, payrollLimit);

        foreach (var allocation in declaration.Allocations)
        {
            var amount = overridesById.Remove(allocation.ReimbursementComponentId, out var approved)
                             ? approved
                             : allocation.DeclaredAmount;

            if (!FbpAmounts.IsValid(amount) || amount > allocation.DeclaredAmount)
            {
                error = "Each approved amount must be a valid currency amount between zero and the declared amount.";

                return false;
            }

            if (amount > remaining)
            {
                error = "Total approved amount cannot exceed the declared or payroll FBP pool.";

                return false;
            }

            remaining -= amount;
            allocations.Add(
                new()
                {
                    ReimbursementComponentId = allocation.ReimbursementComponentId,
                    DeclaredAmount = allocation.DeclaredAmount,
                    ApprovedAmount = amount
                });
        }

        if (overridesById.Count != 0)
        {
            error = "Overrides must reference components on the declaration.";

            return false;
        }

        error = string.Empty;

        return true;
    }

    internal static void Apply(EmployeeFbpDeclaration declaration, List<FbpAllocationSnapshot> allocations)
    {
        declaration.Allocations = allocations;
        declaration.Status = FbpDeclarationStatus.Approved;
    }
}