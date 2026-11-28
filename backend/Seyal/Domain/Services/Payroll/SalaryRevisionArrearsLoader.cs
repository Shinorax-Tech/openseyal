using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Services.Payroll;

internal sealed record SalaryRevisionArrears(SalaryRevision Revision, List<PaySlip> HistoricalPayslips);

internal static class SalaryRevisionArrearsLoader
{
    public static async Task<ILookup<Guid, SalaryRevisionArrears>> LoadAsync(AppDbContext db,
                                                                             Guid organizationId,
                                                                             IReadOnlyCollection<Guid> employeeIds,
                                                                             DateOnly periodStart,
                                                                             DateOnly periodEnd,
                                                                             DateOnly payDate,
                                                                             PayrollRunType runType,
                                                                             Guid? regeneratingPayslipId,
                                                                             CancellationToken ct)
    {
        if (runType != PayrollRunType.Regular)
            return Array.Empty<SalaryRevisionArrears>().ToLookup(a => a.Revision.EmployeeId);

        var payoutMonth = new DateOnly(payDate.Year, payDate.Month, 1);
        var payoutMonthEnd = payoutMonth.AddDays(DateTime.DaysInMonth(payDate.Year, payDate.Month) - 1);
        var revisions = await db.SalaryRevisions.AsNoTracking()
                                .Where(r => r.OrganizationId == organizationId &&
                                            employeeIds.Contains(r.EmployeeId) &&
                                            r.RevisionStatus == RevisionStatus.Approved &&
                                            r.EffectiveFrom <= periodEnd)
                                .OrderBy(r => r.EffectiveFrom).ThenBy(r => r.Id)
                                .ToListAsync(ct);

        var scheduled = revisions.Where(r => r.PayoutMonth >= payoutMonth && r.PayoutMonth <= payoutMonthEnd).ToList();

        if (scheduled.Count == 0)
            return Array.Empty<SalaryRevisionArrears>().ToLookup(a => a.Revision.EmployeeId);

        var scheduledIds = scheduled.Select(r => r.Id).ToArray();
        var alreadyAllocated = await db.PaySlipLineItems.AsNoTracking()
                                       .Where(l => l.OrganizationId == organizationId &&
                                                   l.SalaryRevisionId.HasValue &&
                                                   scheduledIds.Contains(l.SalaryRevisionId.Value) &&
                                                   l.PaySlipId != regeneratingPayslipId &&
                                                   l.PaySlip.Status != PayslipStatus.Cancelled)
                                       .Select(l => l.SalaryRevisionId!.Value).Distinct().ToListAsync(ct);

        var due = scheduled.Where(r => !alreadyAllocated.Contains(r.Id)).ToList();

        if (due.Count == 0)
            return Array.Empty<SalaryRevisionArrears>().ToLookup(a => a.Revision.EmployeeId);

        var dueEmployeeIds = due.Select(r => r.EmployeeId).Distinct().ToArray();
        var earliestEffectiveDate = due.Min(r => r.EffectiveFrom);
        var historical = await db.PaySlips.AsNoTracking().Include(p => p.LineItems)
                                 .Where(p => p.OrganizationId == organizationId &&
                                             dueEmployeeIds.Contains(p.EmployeeId) &&
                                             p.PayPeriodEnd < periodStart &&
                                             p.PayPeriodEnd >= earliestEffectiveDate &&
                                             (p.Status == PayslipStatus.Generated || p.Status == PayslipStatus.Paid))
                                 .ToListAsync(ct);

        var timelines = revisions.ToLookup(r => r.EmployeeId);
        var historicalByEmployee = historical.ToLookup(p => p.EmployeeId);

        return due.Select(revision =>
                  {
                      var next = timelines[revision.EmployeeId]
                          .FirstOrDefault(r => r.EffectiveFrom > revision.EffectiveFrom);
                      var slips = historicalByEmployee[revision.EmployeeId]
                                  .Where(p => p.PayPeriodEnd >= revision.EffectiveFrom &&
                                              (next == null || p.PayPeriodEnd < next.EffectiveFrom))
                                  .ToList();

                      return new SalaryRevisionArrears(revision, slips);
                  })
                  .ToLookup(a => a.Revision.EmployeeId);
    }
}