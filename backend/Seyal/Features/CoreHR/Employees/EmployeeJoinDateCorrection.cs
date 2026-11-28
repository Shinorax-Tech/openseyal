using Seyal.Data;
using Seyal.Domain.Entities;

namespace Seyal.Features.CoreHR.Employees;

internal static class EmployeeJoinDateCorrection
{
    public static async Task<bool> TryApplyAsync(AppDbContext db,
                                                 Employee employee,
                                                 DateOnly joinedAt,
                                                 CancellationToken ct)
    {
        if (joinedAt == default)
            return false;

        var oldJoinedAt = employee.JoinedAt;
        var activeAssignments = employee.Assignments.Where(a => a.CancelledAt == null).ToArray();
        var initial = activeAssignments.SingleOrDefault(a => a.EffectiveFrom == oldJoinedAt);

        if (activeAssignments.Length > 0 && initial == null)
            return false;

        if (initial != null && activeAssignments.Any(a => a.Id != initial.Id && a.EffectiveFrom <= joinedAt))
            return false;

        if (initial?.EffectiveTo is { } effectiveTo && joinedAt >= effectiveTo)
            return false;

        if (await EmployeeHistoryRegistry.HasRecordsBeforeAsync(db, employee.Id, joinedAt, ct))
            return false;

        if (initial != null)
            initial.EffectiveFrom = joinedAt;

        employee.JoinedAt = joinedAt;

        return true;
    }
}