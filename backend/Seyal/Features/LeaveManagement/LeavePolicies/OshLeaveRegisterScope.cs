using Seyal.Data;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Services;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

public sealed class OshLeaveRegisterScope(AppDbContext db,
                                          IEmployeeAssignmentService assignments,
                                          EarnedLeaveCoverageResolver coverage)
{
    public async Task<(Guid BranchId, Guid? DepartmentId, string Establishment, string? Department, string Name,
        DateOnly JoinedAt)> ResolveAsync(Guid organizationId,
                                         Guid employeeId,
                                         int year,
                                         Guid? branchId,
                                         CancellationToken ct)
    {
        var today = await assignments.TodayAsync(organizationId, ct);

        if (year < 1900 || year > today.Year)
            throw new ApiException(400, "Select an existing calendar year.");

        var employee = await db.Employees.Where(e => e.Id == employeeId)
                               .Select(e => new { e.JoinedAt, e.ExitDate, e.User.FirstName, e.User.LastName })
                               .SingleOrDefaultAsync(ct);
        var cutoff = year == today.Year ? today : new(year, 12, 31);

        if (employee == null || employee.JoinedAt > cutoff || employee.ExitDate?.Year < year)
            throw new ApiException(404, "There is no employment record for this year.");

        if (employee.ExitDate < cutoff)
            cutoff = employee.ExitDate!.Value;

        if (branchId is { } scopeBranchId)
        {
            var start = new DateOnly(year, 1, 1);
            var cutoffForQuery = cutoff;
            var interval = await db.EmployeeAssignments.Where(a => a.EmployeeId == employeeId &&
                                                                   a.BranchId == scopeBranchId &&
                                                                   a.CancelledAt == null &&
                                                                   a.EffectiveFrom <= cutoffForQuery &&
                                                                   (a.EffectiveTo == null || a.EffectiveTo > start))
                                   .OrderByDescending(a => a.EffectiveFrom)
                                   .Select(a => new { a.EffectiveTo }).FirstOrDefaultAsync(ct);

            if (interval == null)
                throw new ApiException(404, "There is no employment assignment for this register.");

            if (interval.EffectiveTo <= cutoff)
                cutoff = interval.EffectiveTo!.Value.AddDays(-1);
        }
        var assignment = await assignments.ResolveAsync(organizationId, employeeId, cutoff, ct);

        if (assignment == null)
            throw new ApiException(404, "There is no employment assignment for this register.");

        var scope = await coverage.ResolveEmployeeAsync(assignment, cutoff, ct);

        if (scope?.AppropriateGovernment != OshAppropriateGovernment.Central ||
            scope.Regime is not (EarnedLeaveRegime.OshCode or EarnedLeaveRegime.Combined))
            throw new ApiException(409, "Form XX requires coverage under the Central OSH Rules.");

        return (assignment.BranchId, assignment.DepartmentId, assignment.Branch.Name, assignment.Department?.Name,
                $"{employee.FirstName} {employee.LastName}".Trim(), employee.JoinedAt);
    }
}