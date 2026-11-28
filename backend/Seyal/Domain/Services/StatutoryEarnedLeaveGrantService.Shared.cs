using System.Text.Json;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Services;

public sealed partial class StatutoryEarnedLeaveGrantService
{
    private async Task<StatutoryAssessmentPosting> StageReviewedSharedAsync(Employee employee,
                                                                            EarnedLeaveCoverage coverage,
                                                                            ApprovedStatutoryAssessment review,
                                                                            CancellationToken ct)
    {
        if (review.ReviewedNewSharedDays is not { } requestedShared || requestedShared < 0m)
            throw new ApiException(400, "Specify the approved shared amount for the new grants, including zero.");

        var osh = await AssessOshAsync(review with { ReviewedTamilNaduServiceStart = null }, employee, coverage, ct);
        var tamil = AssessTamilNadu(
            review with { OshWorkerCategory = null, ApprovedOshRounding = null },
            employee,
            coverage);
        var oldOsh = await ReadPreviousAsync(employee.Id, EarnedLeaveRegime.OshCode, osh.Period, ct);
        var oldTamil = await ReadPreviousAsync(employee.Id, EarnedLeaveRegime.TamilNaduShops, tamil.Period, ct);
        var common = await db.StatutoryLeaveLots.Where(l => l.EmployeeId == employee.Id &&
                                                            !l.ProtectedRefusal &&
                                                            l.PeriodStart == osh.Period &&
                                                            l.SharedTamilNaduPeriodStart == tamil.Period)
                             .SumAsync(
                                 l => l.SharedFromLotId == null
                                          ? l.SharedTamilNaduCreditedDays
                                          : l.SharedTransferredDays,
                                 ct);
        var previouslyCredited = oldOsh.Credited + oldTamil.Credited - common;
        var sources = new StatutoryAssessmentSource[]
        {
            new(EarnedLeaveRegime.OshCode, osh.Period, osh.Days, oldOsh.Credited),
            new(EarnedLeaveRegime.TamilNaduShops, tamil.Period, tamil.Days, oldTamil.Credited)
        };

        if (oldOsh.Latest > review.Through || oldTamil.Latest > review.Through)
            throw new ApiException(409, "A more recent assessment already exists for an overlapping period.");

        var pendingOsh = osh.Days - oldOsh.Credited;
        var pendingTamil = tamil.Days - oldTamil.Credited - oldTamil.Withheld;

        if (pendingOsh < 0m || pendingTamil < 0m)
            throw new ApiException(409, "Reconcile reductions in existing statutory credits before posting.");

        var transfers = review.ReviewedExistingShares ?? [];
        var ids = transfers.Select(t => t.LotId).ToArray();
        var existingMatches = await db.StatutoryLeaveLots.Where(l => l.EmployeeId == employee.Id &&
                                                                     l.AssessmentThrough == review.Through &&
                                                                     l.SharedFromLotId != null &&
                                                                     ids.Contains(l.SharedFromLotId.Value))
                                      .ToDictionaryAsync(l => l.SharedFromLotId!.Value, ct);
        var previousNewShared = await db.StatutoryLeaveLots.Where(l => l.EmployeeId == employee.Id &&
                                                                       l.AssessmentThrough == review.Through &&
                                                                       l.PeriodStart == osh.Period &&
                                                                       l.SharedTamilNaduPeriodStart == tamil.Period &&
                                                                       l.SharedFromLotId == null &&
                                                                       !l.ProtectedRefusal)
                                        .SumAsync(l => l.SharedTamilNaduCreditedDays, ct);

        var shared = requestedShared - previousNewShared;

        if (shared < 0m)
            throw new ApiException(409, "The reviewed shared amount cannot replace an already posted amount.");

        var toMatch = transfers.Where(t => !existingMatches.ContainsKey(t.LotId)).ToArray();

        if (transfers.Any(t => existingMatches.TryGetValue(t.LotId, out var prior) &&
                               (prior.SharedTransferredDays != t.Days ||
                                prior.PeriodStart != osh.Period ||
                                prior.SharedTamilNaduPeriodStart != tamil.Period)))
            throw new ApiException(409, "An existing share has a different amount or assessment period.");

        var toMatchIds = toMatch.Select(t => t.LotId).ToArray();
        var originals = await db.StatutoryLeaveLots.Include(l => l.Coverage)
                                .Where(l => l.EmployeeId == employee.Id && toMatchIds.Contains(l.Id))
                                .ToDictionaryAsync(l => l.Id, ct);
        var tamilHeadroom = Math.Max(0m, 45m - await ReadTamilNaduBalanceAsync(employee.Id, ct));
        var reviewedMatches = new List<(StatutoryLeaveLot Original, decimal Days, EarnedLeaveRegime Source)>();

        foreach (var item in toMatch)
        {
            if (!originals.TryGetValue(item.LotId, out var original) ||
                original.ProtectedRefusal ||
                original.SharedTamilNaduPeriodStart != null ||
                original.AvailableFrom > review.Through ||
                item.Days <= 0m ||
                item.Days > original.RemainingDays - original.ReservedDays)
            {
                throw new ApiException(
                    409,
                    "A proposed match must use unused, unreserved days from an ordinary source lot.");
            }

            var source = original.SourceRegime ?? original.Coverage.Regime;

            if (source == EarnedLeaveRegime.OshCode && original.PeriodStart == osh.Period)
            {
                pendingTamil -= item.Days;
                tamilHeadroom -= item.Days;
            }
            else if (source == EarnedLeaveRegime.TamilNaduShops && original.PeriodStart == tamil.Period)
                pendingOsh -= item.Days;
            else
                throw new ApiException(409, "The original lot must cover the assessed period of its statutory source.");

            reviewedMatches.Add((original, item.Days, source));
        }

        if (pendingOsh < 0m || pendingTamil < 0m || shared > Math.Min(pendingOsh, pendingTamil))
            throw new ApiException(409, "The matches exceed one of the independently assessed entitlements.");
        if (shared > tamilHeadroom)
            throw new ApiException(409, "Shared days exceed Tamil Nadu accumulation headroom.");

        var oshOnly = pendingOsh - shared;
        var tamilOnly = Math.Min(pendingTamil - shared, tamilHeadroom - shared);
        var withheld = pendingTamil - shared - tamilOnly;
        var newCredit = shared + oshOnly + tamilOnly;

        if (newCredit == 0m && withheld == 0m && reviewedMatches.Count == 0)
        {
            return new(
                null,
                coverage.Id,
                osh.Period,
                previouslyCredited + oldTamil.Withheld,
                previouslyCredited,
                0m,
                0m,
                sources);
        }

        await EnsureNoSeparationQuoteAsync(
            employee.Id,
            review.Through,
            [EarnedLeaveRegime.OshCode, EarnedLeaveRegime.TamilNaduShops],
            ct);
        var trace = JsonSerializer.Serialize(
            new
            {
                Osh = JsonSerializer.Deserialize<JsonElement>(osh.Trace),
                TamilNadu = JsonSerializer.Deserialize<JsonElement>(tamil.Trace),
                NewSharedDays = shared,
                ExistingShares = toMatch
            });
        var balance = await LoadBalanceAsync(employee, ct);
        StatutoryLeaveLot? firstLot = null;

        foreach (var (original, days, source) in reviewedMatches)
        {
            original.RemainingDays -= days;
            var lot = CreateLot(employee, coverage, review, EarnedLeaveRegime.OshCode, osh.Period, trace);
            lot.SharedFromLotId = original.Id;
            lot.SharedTransferredDays = days;
            lot.SharedTamilNaduPeriodStart = tamil.Period;
            lot.SharedTamilNaduCreditedDays = source == EarnedLeaveRegime.OshCode ? days : 0m;
            lot.GrantedDays = source == EarnedLeaveRegime.TamilNaduShops ? days : 0m;
            lot.RemainingDays = days;
            db.StatutoryLeaveLots.Add(lot);
            firstLot ??= lot;
        }

        if (shared > 0m)
        {
            var lot = StageCredit(
                employee,
                coverage,
                review,
                EarnedLeaveRegime.OshCode,
                osh.Period,
                trace,
                shared,
                0m,
                balance);
            lot.SharedTamilNaduPeriodStart = tamil.Period;
            lot.SharedTamilNaduCreditedDays = shared;
            firstLot ??= lot;
        }

        if (oshOnly > 0m)
        {
            var lot = StageCredit(
                employee,
                coverage,
                review,
                EarnedLeaveRegime.OshCode,
                osh.Period,
                trace,
                oshOnly,
                0m,
                balance);
            firstLot ??= lot;
        }

        if (tamilOnly > 0m || withheld > 0m)
        {
            var lot = StageCredit(
                employee,
                coverage,
                review,
                EarnedLeaveRegime.TamilNaduShops,
                tamil.Period,
                trace,
                tamilOnly,
                withheld,
                balance);
            firstLot ??= lot;
        }

        return new(
            firstLot!.Id,
            coverage.Id,
            osh.Period,
            previouslyCredited + newCredit + oldTamil.Withheld + withheld,
            previouslyCredited,
            newCredit,
            withheld,
            sources);
    }

    private async Task EnsureNoSeparationQuoteAsync(Guid employeeId,
                                                    DateOnly through,
                                                    EarnedLeaveRegime[] sources,
                                                    CancellationToken ct)
    {
        var query = db.StatutoryLeaveCashouts.Where(q => q.EmployeeId == employeeId &&
                                                         q.AsOf >= through &&
                                                         q.Kind == StatutoryLeaveCashoutKind.Separation &&
                                                         q.State != StatutoryLeaveCashoutState.Released);
        query = sources.Length == 1
                    ? query.Where(q => (q.SourceRegime ?? q.Coverage.Regime) == sources[0])
                    : query.Where(q => (q.SourceRegime ?? q.Coverage.Regime) == sources[0] ||
                                       (q.SourceRegime ?? q.Coverage.Regime) == sources[1]);

        if (await query.AnyAsync(ct))
        {
            throw new ApiException(
                409,
                "An active separation cashout already accounts for this source. Review the cashout before posting further entitlement.");
        }
    }

    private async Task<(decimal Credited, decimal Withheld, DateOnly? Latest)> ReadPreviousAsync(Guid employeeId,
        EarnedLeaveRegime source,
        DateOnly period,
        CancellationToken ct)
    {
        var rows = await db.StatutoryLeaveLots.Where(l => l.EmployeeId == employeeId &&
                                                          !l.ProtectedRefusal &&
                                                          ((l.PeriodStart == period &&
                                                            (l.SourceRegime ?? l.Coverage.Regime) == source) ||
                                                           (source == EarnedLeaveRegime.TamilNaduShops &&
                                                            l.SharedTamilNaduPeriodStart == period)))
                           .Select(l => new
                           {
                               l.AssessmentThrough, l.WithheldAtAccumulationLimit,
                               Credited = source == EarnedLeaveRegime.TamilNaduShops &&
                                          l.SharedTamilNaduPeriodStart == period
                                              ? l.SharedTamilNaduCreditedDays
                                              : l.GrantedDays - l.Corrections.Sum(c => c.Days)
                           }).ToListAsync(ct);

        return (rows.Sum(l => l.Credited), rows.Sum(l => l.WithheldAtAccumulationLimit),
                rows.Count == 0 ? null : rows.Max(l => l.AssessmentThrough));
    }

    private Task<decimal> ReadTamilNaduBalanceAsync(Guid employeeId, CancellationToken ct)
        => db.StatutoryLeaveLots.Where(l => l.EmployeeId == employeeId &&
                                            !l.ProtectedRefusal &&
                                            ((l.SourceRegime ?? l.Coverage.Regime) ==
                                             EarnedLeaveRegime.TamilNaduShops ||
                                             l.SharedTamilNaduPeriodStart != null)).SumAsync(l => l.RemainingDays, ct);

    private async Task<LeaveBalance> LoadBalanceAsync(Employee employee, CancellationToken ct)
    {
        var balance =
            db.LeaveBalances.Local.SingleOrDefault(b => b.EmployeeId == employee.Id && b.LeaveType == LeaveType.Earned);
        balance ??= await db.LeaveBalances.IgnoreQueryFilters(["SoftDelete"])
                            .SingleOrDefaultAsync(
                                b => b.EmployeeId == employee.Id && b.LeaveType == LeaveType.Earned,
                                ct);

        if (balance is { DeletedAt: not null })
            throw new ApiException(409, "Restore the archived earned balance before posting statutory leave.");

        if (balance != null)
            return balance;

        balance = new()
            { OrganizationId = employee.OrganizationId, EmployeeId = employee.Id, LeaveType = LeaveType.Earned };
        db.LeaveBalances.Add(balance);

        return balance;
    }

    private StatutoryLeaveLot StageCredit(Employee employee,
                                          EarnedLeaveCoverage coverage,
                                          ApprovedStatutoryAssessment review,
                                          EarnedLeaveRegime source,
                                          DateOnly period,
                                          string trace,
                                          decimal posted,
                                          decimal withheld,
                                          LeaveBalance balance)
    {
        var lot = CreateLot(employee, coverage, review, source, period, trace);
        lot.GrantedDays = posted;
        lot.RemainingDays = posted;
        lot.WithheldAtAccumulationLimit = withheld;
        db.StatutoryLeaveLots.Add(lot);

        if (posted > 0m)
        {
            balance.Balance += posted;
            db.LeaveTransactions.Add(
                new()
                {
                    OrganizationId = employee.OrganizationId, EmployeeId = employee.Id, LeaveType = LeaveType.Earned,
                    Type = LeaveTransactionType.Credit, Change = posted, AttributionDate = review.Through,
                    OrganizationEarnedChange = 0m,
                    Note = $"Reviewed statutory earned leave ({lot.Id})"
                });
        }

        return lot;
    }

    private static StatutoryLeaveLot CreateLot(Employee employee,
                                               EarnedLeaveCoverage coverage,
                                               ApprovedStatutoryAssessment review,
                                               EarnedLeaveRegime source,
                                               DateOnly period,
                                               string trace)
        => new()
        {
            OrganizationId = employee.OrganizationId, EmployeeId = employee.Id, CoverageId = coverage.Id,
            SourceRegime = source,
            PeriodStart = period, AssessmentThrough = review.Through, AvailableFrom = review.Through,
            ReviewReference = review.ReviewReference.Trim(), ReviewedByUserId = review.ReviewedByUserId,
            CalculationJson = trace
        };
}