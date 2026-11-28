using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Services.Payroll;

public class PayslipAllocationService(AppDbContext db)
{
    public async Task<List<PayslipBranchAllocation>> CalculateAsync(PaySlip slip,
                                                                    Employee employee,
                                                                    CancellationToken ct)
    {
        var from = slip.PayPeriodStart > employee.JoinedAt ? slip.PayPeriodStart : employee.JoinedAt;
        var to = employee.ExitDate.HasValue && employee.ExitDate < slip.PayPeriodEnd
                     ? employee.ExitDate.Value
                     : slip.PayPeriodEnd;

        if (to < from)
            throw new ApiException(409, "Payslip has no covered employment days.");

        var history = await db.EmployeeAssignments.IgnoreQueryFilters(["SoftDelete"]).AsNoTracking()
                              .Include(a => a.Branch)
                              .Where(a => a.EmployeeId == employee.Id &&
                                          a.CancelledAt == null &&
                                          a.EffectiveFrom <= to &&
                                          (a.EffectiveTo == null || a.EffectiveTo > from)).OrderBy(a => a.EffectiveFrom)
                              .ToListAsync(ct);
        var segments = history.Select(a => new
        {
            a.BranchId, a.Branch.Name,
            Start = a.EffectiveFrom > from ? a.EffectiveFrom : from,
            End = a.EffectiveTo.HasValue && a.EffectiveTo.Value.AddDays(-1) < to ? a.EffectiveTo.Value.AddDays(-1) : to
        }).ToArray();
        var totalDays = to.DayNumber - from.DayNumber + 1;

        if (segments.Sum(s => s.End.DayNumber - s.Start.DayNumber + 1) != totalDays)
            throw new ApiException(409, "Assignment history does not cover the entire payslip period.");

        var owner = history.Single(a => a.EffectiveFrom <= to && (a.EffectiveTo == null || to < a.EffectiveTo));

        if (slip.BranchId != Guid.Empty && slip.BranchId != owner.BranchId)
            throw new ApiException(409, "Payslip ownership cannot change during regeneration.");

        slip.BranchId = owner.BranchId;
        slip.BranchName = owner.Branch.Name;
        var result = new List<PayslipBranchAllocation>();

        foreach (var line in slip.LineItems)
        {
            var roundedAmount = Math.Round(line.Amount, 2, MidpointRounding.ToEven);

            if (line.AttributionBranchId.HasValue)
            {
                var branch = await db.Branches.IgnoreQueryFilters(["SoftDelete"]).AsNoTracking()
                                     .SingleAsync(b => b.Id == line.AttributionBranchId, ct);
                var date = line.AttributionDate ?? to;
                result.Add(
                    new()
                    {
                        OrganizationId = slip.OrganizationId, EmployeeId = employee.Id, BranchId = branch.Id,
                        BranchName = branch.Name,
                        PaySlipId = slip.Id, PaySlipLineItemId = line.Id, SegmentStart = date, SegmentEnd = date,
                        Amount = roundedAmount
                    });

                continue;
            }
            decimal allocated = 0;

            for (var i = 0; i < segments.Length; i++)
            {
                var segment = segments[i];
                var amount = i == segments.Length - 1
                                 ? roundedAmount - allocated
                                 : Math.Round(
                                     roundedAmount * (segment.End.DayNumber - segment.Start.DayNumber + 1) / totalDays,
                                     2,
                                     MidpointRounding.ToEven);
                allocated += amount;
                result.Add(
                    new()
                    {
                        OrganizationId = slip.OrganizationId, EmployeeId = employee.Id, BranchId = segment.BranchId,
                        BranchName = segment.Name,
                        PaySlipId = slip.Id, PaySlipLineItemId = line.Id, SegmentStart = segment.Start,
                        SegmentEnd = segment.End, Amount = amount
                    });
            }
        }

        return result;
    }

    public async Task ReplaceDraftAsync(PaySlip slip, Employee employee, CancellationToken ct)
    {
        if (slip.Status != PayslipStatus.Draft)
            throw new ApiException(409, "Finalized allocations are immutable.");

        var existing = await db.PayslipBranchAllocations.Where(a => a.PaySlipId == slip.Id).ToListAsync(ct);
        db.PayslipBranchAllocations.RemoveRange(existing);
        db.PayslipBranchAllocations.AddRange(await CalculateAsync(slip, employee, ct));
    }
}