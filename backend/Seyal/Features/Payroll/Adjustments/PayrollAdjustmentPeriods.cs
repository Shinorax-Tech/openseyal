using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;

namespace Seyal.Features.Payroll.Adjustments;

internal static class PayrollAdjustmentPeriods
{
    internal static IQueryable<PaySlip> Finalized(AppDbContext db)

        // Keep deleted payslips excluded when the outer adjustment query opts into deleted rows.
        => db.PaySlips.Where(p => p.DeletedAt == null &&
                                  (p.Status == PayslipStatus.Generated || p.Status == PayslipStatus.Paid));

    internal static Task<bool> IsLockedAsync(AppDbContext db,
                                             Guid employeeId,
                                             DateOnly start,
                                             DateOnly end,
                                             CancellationToken ct)
        => Finalized(db).AnyAsync(
            p => p.EmployeeId == employeeId &&
                 p.PayPeriodStart <= end &&
                 p.PayPeriodEnd >= start,
            ct);
}