using Microsoft.EntityFrameworkCore.ChangeTracking;
using Seyal.Domain.Entities;

namespace Seyal.Data;

/// <summary>Allocation employee, organization, and line relationships are persistence invariants.</summary>
internal static class AllocationIntegrity
{
    public static async Task ValidateAsync(AppDbContext db, EntityEntry entry, CancellationToken ct)
    {
        var record = (IHistoricalOrgStamped)entry.Entity;
        var employeeId = record.EmployeeId;

        if (entry.Entity is PayslipBranchAllocation cost)
        {
            var parent = db.PaySlips.Local.FirstOrDefault(p => p.Id == cost.PaySlipId) ??
                         await db.PaySlips.IgnoreQueryFilters(["SoftDelete"])
                                 .SingleOrDefaultAsync(p => p.Id == cost.PaySlipId, ct) ??
                         throw new ApiException(409, "Allocation parent does not exist.");

            if (parent.OrganizationId != record.OrganizationId || parent.EmployeeId != employeeId)
                throw new ApiException(409, "Allocation employee and organization must match its parent.");

            var validLine =
                db.PaySlipLineItems.Local.Any(l
                    => l.Id == cost.PaySlipLineItemId &&
                       l.PaySlipId == cost.PaySlipId &&
                       l.OrganizationId == record.OrganizationId) ||
                await db.PaySlipLineItems.AnyAsync(
                    l => l.Id == cost.PaySlipLineItemId &&
                         l.PaySlipId == cost.PaySlipId &&
                         l.OrganizationId == record.OrganizationId,
                    ct);

            if (!validLine)
                throw new ApiException(409, "Allocation line must belong to its payslip.");
        }
        else if (entry.Entity is RequestDayAllocation day)
        {
            if (day.LeaveRequestId.HasValue)
            {
                var parent = db.LeaveRequests.Local.FirstOrDefault(p => p.Id == day.LeaveRequestId) ??
                             await db.LeaveRequests.IgnoreQueryFilters(["SoftDelete"])
                                     .SingleOrDefaultAsync(p => p.Id == day.LeaveRequestId, ct) ??
                             throw new ApiException(409, "Allocation parent does not exist.");

                if (parent.OrganizationId != record.OrganizationId || parent.EmployeeId != employeeId)
                    throw new ApiException(409, "Allocation employee and organization must match its parent.");
            }
            else if (day.WfhRequestId.HasValue)
            {
                var parent = db.WfhRequests.Local.FirstOrDefault(p => p.Id == day.WfhRequestId) ??
                             await db.WfhRequests.IgnoreQueryFilters(["SoftDelete"])
                                     .SingleOrDefaultAsync(p => p.Id == day.WfhRequestId, ct) ??
                             throw new ApiException(409, "Allocation parent does not exist.");

                if (parent.OrganizationId != record.OrganizationId || parent.EmployeeId != employeeId)
                    throw new ApiException(409, "Allocation employee and organization must match its parent.");
            }
        }
    }
}