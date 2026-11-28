using Seyal.Data;
using Seyal.Domain.Entities.Payroll;

namespace Seyal.Domain.Services.Approvals;

public static class ReimbursementReservations
{
    public static async Task ReserveAsync(AppDbContext db, ReimbursementClaim claim, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction == null)
            throw new InvalidOperationException("Reimbursement reservations require a transaction.");

        if (claim.ReservedAmount != 0)
            throw new ApiException(409, "Release the existing reimbursement reservation before editing.");

        var component = await db.ReimbursementComponents.SingleAsync(c => c.Id == claim.ReimbursementComponentId, ct);
        var year = claim.ClaimDate.Month >= 4 ? claim.ClaimDate.Year : claim.ClaimDate.Year - 1;
        var period = component.IsFbpComponent
                         ? FiscalPeriod.FromIndianFiscalYear(year)
                         : FiscalPeriod.FromMonth(claim.ClaimDate.Year, claim.ClaimDate.Month);
        var balance = await db.ReimbursementBalances.SingleOrDefaultAsync(
                          b => b.EmployeeId == claim.EmployeeId &&
                               b.ReimbursementComponentId == claim.ReimbursementComponentId &&
                               b.FiscalPeriod.StartDate == period.StartDate &&
                               b.FiscalPeriod.EndDate == period.EndDate,
                          ct);

        if (balance == null)
        {
            if (component.IsFbpComponent)
                throw new ApiException(409, "Approve the FBP declaration before submitting this claim.");

            balance = new()
            {
                OrganizationId = claim.OrganizationId,
                EmployeeId = claim.EmployeeId,
                ReimbursementComponentId = claim.ReimbursementComponentId,
                FiscalPeriod = period,
                TotalAllotted = component.MaxLimit
            };
            db.ReimbursementBalances.Add(balance);
        }

        if (claim.ClaimedAmount <= 0 || claim.ClaimedAmount > balance.AvailableBalance)
            throw new ApiException(409, "Claimed amount exceeds the available reimbursement balance.");

        balance.PendingAmount += claim.ClaimedAmount;
        claim.ReservedAmount = claim.ClaimedAmount;
        claim.ReservationBalance = balance;
        claim.ReservationBalanceId = balance.Id;
    }

    public static async Task<ReimbursementBalance> GetReservedBalanceAsync(AppDbContext db,
                                                                           ReimbursementClaim claim,
                                                                           CancellationToken ct)
    {
        var balance = claim.ReservationBalance ??
                      await db.ReimbursementBalances.SingleOrDefaultAsync(
                          b => b.Id == claim.ReservationBalanceId &&
                               b.EmployeeId == claim.EmployeeId &&
                               b.ReimbursementComponentId == claim.ReimbursementComponentId,
                          ct);

        if (balance == null ||
            balance.OrganizationId != claim.OrganizationId ||
            balance.EmployeeId != claim.EmployeeId ||
            balance.ReimbursementComponentId != claim.ReimbursementComponentId)
            throw new ApiException(409, "The reimbursement reservation balance is unavailable.");

        return balance;
    }

    public static async Task ReleaseAsync(AppDbContext db, ReimbursementClaim claim, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction == null)
            throw new InvalidOperationException("Reimbursement reservations require a transaction.");

        if (claim.ReservedAmount == 0)
            return;

        var balance = await GetReservedBalanceAsync(db, claim, ct);

        if (balance.PendingAmount < claim.ReservedAmount)
            throw new ApiException(409, "The reimbursement reservation is unavailable.");

        balance.PendingAmount -= claim.ReservedAmount;
        claim.ReservedAmount = 0;
    }
}