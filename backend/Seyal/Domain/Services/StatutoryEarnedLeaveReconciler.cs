using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Leave;

namespace Seyal.Domain.Services;

public sealed class StatutoryEarnedLeaveReconciler(AppDbContext db,
                                                   IEmployeeAssignmentService assignments,
                                                   EarnedLeaveCoverageResolver coverageResolver,
                                                   StatutoryEarnedLeaveGrantService grantService,
                                                   TimeProvider clock)
{
    public async Task ReconcileBranchAsync(Guid branchId, DateOnly completedThrough, CancellationToken ct = default)
    {
        var organizationId = db.CurrentOrganizationId!.Value;
        var earliest = await db.EarnedLeaveCoverages.Where(c => c.EffectiveFrom <= completedThrough &&
                                                                (c.AutoPost || c.Regime == EarnedLeaveRegime.Combined))
                               .MinAsync(c => (DateOnly?)c.EffectiveFrom, ct);

        if (earliest == null)
            return;

        var employeeIds = await (from assignment in db.EmployeeAssignments
                                 let employee = assignment.Employee
                                 let cutoff = employee.ExitDate < completedThrough
                                                  ? employee.ExitDate!.Value
                                                  : completedThrough
                                 where assignment.BranchId == branchId &&
                                       assignment.CancelledAt == null &&
                                       employee.JoinedAt <= cutoff &&
                                       cutoff >= earliest.Value &&
                                       assignment.EffectiveFrom <= cutoff &&
                                       (assignment.EffectiveTo == null || assignment.EffectiveTo > cutoff)
                                 select employee.Id).Distinct().OrderBy(id => id).ToListAsync(ct);

        foreach (var employeeId in employeeIds)
        {
            var employee = await db.Employees.AsNoTracking()
                                   .SingleOrDefaultAsync(e => e.Id == employeeId, ct);

            if (employee == null)
                continue;

            var through = employee.ExitDate < completedThrough ? employee.ExitDate!.Value : completedThrough;
            var firstYear = Math.Max(earliest.Value.Year, employee.JoinedAt.Year);

            for (var year = firstYear; year <= through.Year; year++)
            {
                var asOf = year < through.Year ? new(year, 12, 31) : through;

                if (asOf < employee.JoinedAt)
                    continue;

                await AssessAsync(organizationId, employeeId, branchId, through, asOf, ct);
                db.ChangeTracker.Clear();
            }
        }
    }

    private async Task AssessAsync(Guid organizationId,
                                   Guid employeeId,
                                   Guid currentBranchId,
                                   DateOnly cutoff,
                                   DateOnly asOf,
                                   CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await assignments.LockAsync(organizationId, employeeId, ct);
        var employee = await db.Employees.AsNoTracking()
                               .SingleOrDefaultAsync(e => e.Id == employeeId, ct);

        if (employee == null || employee.JoinedAt > asOf || employee.ExitDate < asOf)
            return;

        var current = await assignments.ResolveAsync(organizationId, employeeId, cutoff, ct);
        var dated = await assignments.ResolveAsync(organizationId, employeeId, asOf, ct);

        if (current?.BranchId != currentBranchId || dated == null)
            return;

        var coverage = await coverageResolver.ResolveEmployeeAsync(dated, asOf, ct);
        string? issue;

        if (coverage == null)
            issue = "Review statutory coverage for the employee's dated assignment.";
        else if (coverage is { Regime: EarnedLeaveRegime.Combined, CombinedTreatment: null })
            issue = "Approve the reconciliation of overlapping statutory entitlements.";
        else if (!coverage.AutoPost)
            return;
        else if (coverage.Regime == EarnedLeaveRegime.OshCode &&
                 !await HasConsistentOshCoverageAsync(employee, asOf, coverage, ct))
            issue = "Review the OSH assessment because its covered assignments or rule terms changed during the year.";
        else
        {
            try
            {
                await grantService.StageAsync(employee, coverage, new(asOf, coverage.ApprovalReference!), ct);
                issue = null;
            }
            catch (ApiException ex) when (ex.StatusCode is 400 or 409)
            {
                issue = ex.Message;
            }
        }

        if (issue == null)
            await ResolveIssuesAsync(db, employee.Id, asOf, coverage!.Regime, clock.GetUtcNow().UtcDateTime, ct);
        else
            await RecordIssueAsync(employee, dated, asOf, coverage?.Regime, issue, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private async Task<bool> HasConsistentOshCoverageAsync(Employee employee,
                                                           DateOnly through,
                                                           EarnedLeaveCoverage expected,
                                                           CancellationToken ct)
    {
        var yearStart = new DateOnly(through.Year, 1, 1);
        var from = employee.JoinedAt > yearStart ? employee.JoinedAt : yearStart;
        var history = await db.EmployeeAssignments.AsNoTracking()
                              .Where(a => a.EmployeeId == employee.Id &&
                                          a.CancelledAt == null &&
                                          a.EffectiveFrom <= through &&
                                          (a.EffectiveTo == null ||
                                           a.EffectiveTo > from))
                              .ToListAsync(ct);
        var branches = history.Select(a => a.BranchId).Distinct().ToArray();
        var designations = history.Where(a => a.DesignationId.HasValue)
                                  .Select(a => a.DesignationId!.Value).Distinct().ToArray();
        var versionDates = await db.EarnedLeaveCoverages.AsNoTracking()
                                   .Where(c => c.EffectiveFrom > from &&
                                               c.EffectiveFrom <= through &&
                                               (!c.BranchId.HasValue ||
                                                branches.Contains(c.BranchId.Value)) &&
                                               (!c.EmployeeId.HasValue ||
                                                c.EmployeeId == employee.Id) &&
                                               (!c.DesignationId.HasValue ||
                                                designations.Contains(c.DesignationId.Value)))
                                   .Select(c => c.EffectiveFrom).Distinct()
                                   .ToListAsync(ct);
        var assignmentDates = history.SelectMany(a => new[] { a.EffectiveFrom, a.EffectiveTo ?? through })
                                     .Where(date => date >= from && date <= through);

        foreach (var date in versionDates.Concat(assignmentDates).Append(from).Distinct())
        {
            var assignment = history.SingleOrDefault(a => a.EffectiveFrom <= date &&
                                                          (a.EffectiveTo == null || a.EffectiveTo > date));

            if (assignment == null)
                return false;

            var selected = await coverageResolver.ResolveEmployeeAsync(assignment, date, ct);

            if (selected is not { AutoPost: true, Regime: EarnedLeaveRegime.OshCode } ||
                selected.AppropriateGovernment != expected.AppropriateGovernment ||
                selected.OshWorkerCategory != expected.OshWorkerCategory ||
                selected.ApprovedOshRounding != expected.ApprovedOshRounding)
                return false;
        }

        return true;
    }

    internal static async Task ResolveIssuesAsync(AppDbContext db,
                                                  Guid employeeId,
                                                  DateOnly through,
                                                  EarnedLeaveRegime regime,
                                                  DateTime resolvedAt,
                                                  CancellationToken ct)
    {
        var query = db.StatutoryLeaveReviewIssues.Where(i => i.EmployeeId == employeeId &&
                                                             i.AssessmentYear == through.Year &&
                                                             i.Through <= through &&
                                                             i.ResolvedAt == null);
        query = regime == EarnedLeaveRegime.Combined
                    ? query.Where(i => i.Regime == EarnedLeaveRegime.Combined ||
                                       i.Regime == EarnedLeaveRegime.OshCode ||
                                       i.Regime == EarnedLeaveRegime.TamilNaduShops)
                    : query.Where(i => i.Regime == regime);
        var issues = await query.ToListAsync(ct);
        foreach (var issue in issues)
            issue.ResolvedAt = resolvedAt;
    }

    private async Task RecordIssueAsync(Employee employee,
                                        EmployeeAssignment assignment,
                                        DateOnly asOf,
                                        EarnedLeaveRegime? regime,
                                        string reason,
                                        CancellationToken ct)
    {
        var issue = await db.StatutoryLeaveReviewIssues.SingleOrDefaultAsync(
                        i => i.EmployeeId == employee.Id &&
                             i.AssessmentYear == asOf.Year &&
                             i.Regime == regime,
                        ct);

        if (issue?.Through > asOf)
            return;

        if (issue == null)
        {
            issue = new()
            {
                OrganizationId = employee.OrganizationId, EmployeeId = employee.Id, AssessmentYear = asOf.Year,
                Regime = regime
            };
            db.StatutoryLeaveReviewIssues.Add(issue);
        }
        issue.BranchId = assignment.BranchId;
        issue.DepartmentId = assignment.DepartmentId;
        issue.Through = asOf;
        issue.Reason = reason;
        issue.ResolvedAt = null;
    }
}