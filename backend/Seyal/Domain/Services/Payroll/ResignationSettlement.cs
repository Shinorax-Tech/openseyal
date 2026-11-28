using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Services.Payroll;

public record SettlementNotice(EmployeeSeparation? Separation, int RequiredDays, int ServedDays);

public static class ResignationSettlement
{
    /// <summary>Caller holds the employee lock and has already authorized payroll access.</summary>
    public static async Task<SettlementNotice> ResolveAsync(AppDbContext db,
                                                            Guid employeeId,
                                                            int requiredDays,
                                                            int servedDays,
                                                            CancellationToken ct,
                                                            Guid? separationId = null)
    {
        var resignation = await db.ResignationRequests.Active().Where(r => r.EmployeeId == employeeId)
                                  .Include(r => r.EmployeeSeparation).SingleOrDefaultAsync(ct);

        if (resignation?.Status is ResignationStatus.Pending or ResignationStatus.WithdrawalPending)
            throw new ApiException(409, "Resolve resignation or withdrawal review before starting settlement.");

        var separation = resignation?.EmployeeSeparation;

        if (separationId.HasValue)
        {
            separation =
                await db.EmployeeSeparations.SingleOrDefaultAsync(
                    s => s.Id == separationId && s.EmployeeId == employeeId,
                    ct) ??
                throw new ApiException(409, "The settlement separation is no longer available.");

            if (resignation != null && resignation.EmployeeSeparationId != separationId)
                throw new ApiException(409, "Settlement no longer matches the approved resignation.");
        }
        else if (separation == null)
        {
            var exit = await db.Employees.Where(e => e.Id == employeeId).Select(e => e.ExitDate).SingleAsync(ct);
            separation = await db.EmployeeSeparations.Where(s => s.EmployeeId == employeeId && s.LastWorkingDay == exit)
                                 .OrderByDescending(s => s.CreatedAt).FirstOrDefaultAsync(ct);
        }

        if (separation?.SettlementDone == true)
            throw new ApiException(409, "This separation has already been settled.");

        return resignation?.Status == ResignationStatus.Approved
                   ? new(
                       separation,
                       resignation.WaiveNoticeShortfall ? 0 : resignation.NoticePeriodDaysRequired,
                       resignation.NoticePeriodDaysServed)
                   : new(separation, requiredDays, servedDays);
    }
}