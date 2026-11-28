using Seyal.Data;

namespace Seyal.Features.Payroll.PayDeductions;

internal static class PayDeductionCap
{
    internal static Task LockEmployeeAsync(AppDbContext db, Guid organizationId, Guid employeeId, CancellationToken ct)
    {
        var key = $"pay-deductions:{organizationId}:{employeeId}";

        return db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", ct);
    }

    // Call with the transaction lock held for operations that add active days.
    internal static Task<decimal> GetActiveDaysAsync(AppDbContext db,
                                                     Guid employeeId,
                                                     DateOnly date,
                                                     Guid? excludedId,
                                                     CancellationToken ct)
        => db.PayDeductions.Where(d => d.EmployeeId == employeeId &&
                                       d.Date == date &&
                                       !d.IsRevoked &&
                                       d.Id != excludedId)
             .SumAsync(d => d.Days, ct);
}