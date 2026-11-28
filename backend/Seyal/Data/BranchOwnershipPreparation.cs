using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Entities.Investments;
using Seyal.Domain.Entities.Payroll;

namespace Seyal.Data;

public static class BranchOwnershipPreparation
{
    public static async Task PrepareAsync(AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        db.ChangeTracker.DetectChanges();

        foreach (var entry in db.ChangeTracker.Entries<Organization>().Where(e => e.State == EntityState.Modified))
        {
            if (entry.Property(c => c.Timezone).IsModified &&
                await db.EmployeeAssignments.AnyAsync(a => a.OrganizationId == entry.Entity.Id, ct))
                throw new ApiException(409, "Organization timezone cannot change after assignment history exists.");
        }

        var entries = db.ChangeTracker.Entries().Where(e => e is
                        {
                            Entity: IHistoricalOrgStamped,
                            State: EntityState.Added or
                                   EntityState.Modified or
                                   EntityState.Deleted
                        })
                        .OrderBy(e => e.Entity is RequestDayAllocation or PayslipBranchAllocation or LeaveTransaction
                                          ? 1
                                          : 0).ToArray();
        var addedEmployees = db.ChangeTracker.Entries<Employee>().Where(e => e.State == EntityState.Added)
                               .Select(e => (e.Entity.OrganizationId, e.Entity.Id)).ToHashSet();
        var employeesToLock = entries.Where(e => e.State == EntityState.Added || e.Entity is AttendanceSession)
                                     .Select(e => (((IHistoricalOrgStamped)e.Entity).OrganizationId,
                                                   EmployeeId: (Guid?)e.Property("EmployeeId").CurrentValue))
                                     .Where(e => e.EmployeeId.HasValue &&
                                                 !addedEmployees.Contains((e.OrganizationId, e.EmployeeId.Value)))
                                     .Distinct().OrderBy(e => e.OrganizationId).GroupBy(e => e.OrganizationId);

        foreach (var group in employeesToLock)
        {
            var ids = group.Select(e => e.EmployeeId!.Value).ToArray();

            // PostgreSQL orders UUIDs consistently before acquiring row locks, independently of tracker order.
            await db.Database.ExecuteSqlAsync(
                $"SELECT 1 FROM \"Employees\" WHERE \"OrganizationId\" = {group.Key} AND \"Id\" = ANY({ids}) ORDER BY \"Id\" FOR UPDATE",
                ct);
        }
        var organizations = new Dictionary<Guid, Organization>();
        var branches = new Dictionary<(Guid OrganizationId, Guid BranchId), Branch>();
        var departments = new Dictionary<(Guid OrganizationId, Guid DepartmentId), string>();
        var assignments = new Dictionary<(Guid OrganizationId, Guid EmployeeId, DateOnly Date), EmployeeAssignment?>();

        foreach (var entry in entries)
        {
            var record = (IHistoricalOrgStamped)entry.Entity;

            if (entry.State == EntityState.Deleted)
            {
                await AllocationIntegrity.ValidateAsync(db, entry, ct);

                continue;
            }

            if (entry.State == EntityState.Modified)
            {
                if (entry.Property("OrganizationId").IsModified ||
                    entry.Property("EmployeeId").IsModified ||
                    entry.Property(nameof(IHistoricalOrgStamped.BranchId)).IsModified ||
                    entry.Property(nameof(IHistoricalOrgStamped.BranchName)).IsModified ||
                    (entry.Metadata.FindProperty("DepartmentId") != null &&
                     (entry.Property("DepartmentId").IsModified || entry.Property("DepartmentName").IsModified)))
                    throw new ApiException(409, "Transaction branch ownership is immutable.");

                var attributionProperty = entry.Entity switch
                {
                    ResignationRequest => "NoticeDate",
                    AttendanceRegularizationRequest => "Date",
                    ReimbursementClaim => "ClaimDate",
                    PayrollAdjustment => "AttributionDate",
                    LeaveTransaction => "AttributionDate",
                    _ => null
                };

                if (attributionProperty != null && entry.Property(attributionProperty).IsModified)
                {
                    throw new ApiException(
                        409,
                        "Transaction attribution date is immutable; create a replacement record.");
                }

                var datedProperty = entry.Entity switch
                {
                    TimeSheet or AttendanceSession or DailyProductivityLog or PayDeduction => "Date",
                    Salary or SalaryRevision => "EffectiveFrom",
                    EmployeeSeparation => "LastWorkingDay",
                    _ => null
                };

                if (datedProperty != null && entry.Property(datedProperty).IsModified)
                {
                    var dateValue = (DateOnly)entry.Property(datedProperty).CurrentValue!;
                    var person = (Guid)entry.Property("EmployeeId").CurrentValue!;
                    var effectiveOwner = await db.EmployeeAssignments.Where(a
                                                     => a.OrganizationId == record.OrganizationId &&
                                                        a.EmployeeId == person &&
                                                        a.CancelledAt == null &&
                                                        a.EffectiveFrom <= dateValue &&
                                                        (a.EffectiveTo == null || dateValue < a.EffectiveTo))
                                                 .Select(a => new { a.BranchId, a.DepartmentId })
                                                 .SingleOrDefaultAsync(ct);

                    if (effectiveOwner == null ||
                        effectiveOwner.BranchId != record.BranchId ||
                        effectiveOwner.DepartmentId != (Guid?)entry.Property("DepartmentId").CurrentValue)
                    {
                        throw new ApiException(
                            409,
                            "Attribution date cannot change the transaction's immutable branch or department ownership.");
                    }
                }
                await AllocationIntegrity.ValidateAsync(db, entry, ct);

                continue;
            }

            if (entry.Entity is ApprovalRound or RequestApprovalStep)
            {
                var parent = entry.Entity is ApprovalRound round
                                 ? (IApprovalRequest?)(round.LeaveRequest ??
                                                       (object?)round.WfhRequest ??
                                                       round.RegularizationRequest ??
                                                       (object?)round.ReimbursementClaim ?? round.ResignationRequest)
                                 : null;

                if (entry.Entity is RequestApprovalStep step)
                {
                    var roundOwner = step.Round;

                    if (roundOwner.OrganizationId != step.OrganizationId ||
                        roundOwner.EmployeeId != step.EmployeeId ||
                        roundOwner.BranchId != step.BranchId ||
                        roundOwner.DepartmentId != step.DepartmentId)
                        throw new ApiException(409, "Approval step ownership must match its round.");
                }

                if (parent != null &&
                    (parent.OrganizationId != record.OrganizationId ||
                     parent.EmployeeId != (Guid)entry.Property("EmployeeId").CurrentValue! ||
                     parent.BranchId != record.BranchId ||
                     parent.DepartmentId != (Guid?)entry.Property("DepartmentId").CurrentValue))
                    throw new ApiException(409, "Approval round ownership must match its request.");

                await AllocationIntegrity.ValidateAsync(db, entry, ct);

                continue;
            }

            if (!organizations.TryGetValue(record.OrganizationId, out var organization))
            {
                organizations[record.OrganizationId] =
                    organization = db.Organizations.Local.FirstOrDefault(c => c.Id == record.OrganizationId) ??
                                   await db.Organizations.AsNoTracking().SingleAsync(
                                       c => c.Id == record.OrganizationId,
                                       ct);
            }
            var today = DateOnly.FromDateTime(
                TimeZoneInfo.ConvertTime(clock.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById(organization.Timezone))
                            .DateTime);
            var employeeId = (Guid?)entry.Property("EmployeeId").CurrentValue;

            if (!employeeId.HasValue)
                throw new ApiException(409, "Branch-owned records require an employee.");

            LeaveRequest? referencedLeave = null;

            if (entry.Entity is LeaveTransaction { ReferenceId: not null } referencedLedger)
            {
                referencedLeave = db.LeaveRequests.Local.FirstOrDefault(r => r.Id == referencedLedger.ReferenceId &&
                                                                             r.OrganizationId ==
                                                                             record.OrganizationId &&
                                                                             r.EmployeeId == employeeId) ??
                                  await db.LeaveRequests.IgnoreQueryFilters(["SoftDelete"]).AsNoTracking()
                                          .SingleOrDefaultAsync(
                                              r => r.Id == referencedLedger.ReferenceId &&
                                                   r.EmployeeId == employeeId,
                                              ct);
            }

            var date = entry.Entity switch
            {
                TimeSheet t => t.Date,
                AttendanceSession s => s.Date,
                AttendanceRegularizationRequest r => r.Date,
                DailyProductivityLog l => l.Date,
                PayDeduction d => d.Date,
                Salary s => s.EffectiveFrom,
                SalaryRevision r => r.EffectiveFrom,
                EmployeeSeparation e => e.LastWorkingDay,
                ResignationRequest r => r.NoticeDate,
                PayrollAdjustment a => a.AttributionDate,
                ReimbursementClaim c => c.ClaimDate,
                PaySlip p => await CoveredEndAsync(db, p, ct),
                RequestDayAllocation a => a.Date,
                LeaveTransaction l => l.AttributionDate ?? today,
                PayslipBranchAllocation a => a.SegmentStart,
                LeaveRequest or
                    WfhRequest or
                    InvestmentDeclaration or
                    EmployeeFbpDeclaration => today,
                _ => throw new ApiException(
                         409,
                         "No branch ownership policy is registered for this transaction type.")
            };
            var assignmentKey = (record.OrganizationId, employeeId.Value, date);

            if (!assignments.TryGetValue(assignmentKey, out var assignment))
            {
                assignments[assignmentKey] = assignment = db.EmployeeAssignments.Local.SingleOrDefault(a
                                                              => a.OrganizationId == record.OrganizationId &&
                                                                 a.EmployeeId == employeeId &&
                                                                 a.CancelledAt == null &&
                                                                 a.EffectiveFrom <= date &&
                                                                 (a.EffectiveTo == null || date < a.EffectiveTo)) ??
                                                          await db.EmployeeAssignments.AsNoTracking()
                                                                  .SingleOrDefaultAsync(
                                                                      a => a.OrganizationId == record.OrganizationId &&
                                                                           a.EmployeeId == employeeId &&
                                                                           a.CancelledAt == null &&
                                                                           a.EffectiveFrom <= date &&
                                                                           (a.EffectiveTo == null ||
                                                                            date < a.EffectiveTo),
                                                                      ct);
            }

            // Advance requests retain submission ownership using the initial assignment before joining.
            // Never use an upcoming transfer to conceal a gap in an existing employee's history.
            var requestStart = entry.Entity switch
            {
                LeaveRequest leave => leave.StartDate,
                WfhRequest wfh => wfh.StartDate,
                LeaveTransaction => referencedLeave?.StartDate,
                _ => null
            };

            if (assignment == null && requestStart.HasValue)
            {
                assignment = await db.EmployeeAssignments.AsNoTracking()
                                     .SingleOrDefaultAsync(
                                         a => a.OrganizationId == record.OrganizationId &&
                                              a.EmployeeId == employeeId &&
                                              a.CancelledAt == null &&
                                              today < a.Employee.JoinedAt &&
                                              requestStart.Value >= a.Employee.JoinedAt &&
                                              a.EffectiveFrom == a.Employee.JoinedAt,
                                         ct);
            }

            if (assignment == null)
            {
                throw new ApiException(
                    409,
                    "A valid employee assignment is required for this transaction date.");
            }

            var inheritedDepartment = false;
            var owner = entry.Entity is PayslipBranchAllocation && record.BranchId != Guid.Empty
                            ? record.BranchId
                            : assignment.BranchId;

            if (referencedLeave != null)
            {
                owner = referencedLeave.BranchId;
                inheritedDepartment = true;
                entry.Property("DepartmentId").CurrentValue = referencedLeave.DepartmentId;
                entry.Property("DepartmentName").CurrentValue = referencedLeave.DepartmentName;
            }

            if (record.BranchId != Guid.Empty && record.BranchId != owner)
            {
                throw new ApiException(
                    409,
                    "The supplied branch does not match the transaction's effective ownership.");
            }

            record.BranchId = owner;

            if (entry.Metadata.FindProperty("DepartmentId") != null && !inheritedDepartment)
            {
                entry.Property("DepartmentId").CurrentValue = assignment.DepartmentId;
                string? departmentName = null;

                if (assignment.DepartmentId is { } departmentId)
                {
                    var departmentKey = (record.OrganizationId, departmentId);

                    if (!departments.TryGetValue(departmentKey, out departmentName))
                    {
                        departments[departmentKey] = departmentName =
                                                         db.Departments.Local.FirstOrDefault(d
                                                             => d.Id == departmentId &&
                                                                d.OrganizationId == record.OrganizationId)?.Name ??
                                                         await db.Departments.IgnoreQueryFilters(["SoftDelete"])
                                                                 .AsNoTracking()
                                                                 .Where(d => d.Id == departmentId &&
                                                                             d.OrganizationId == record.OrganizationId)
                                                                 .Select(d => d.Name).SingleAsync(ct);
                    }
                }
                entry.Property("DepartmentName").CurrentValue = departmentName;
            }

            await AllocationIntegrity.ValidateAsync(db, entry, ct);
            var branchKey = (record.OrganizationId, owner);

            if (!branches.TryGetValue(branchKey, out var branch))
            {
                branches[branchKey] =
                    branch = db.Branches.Local.FirstOrDefault(b
                                 => b.Id == owner && b.OrganizationId == record.OrganizationId) ??
                             await db.Branches.IgnoreQueryFilters(["SoftDelete"]).AsNoTracking().SingleAsync(
                                 b => b.Id == owner && b.OrganizationId == record.OrganizationId,
                                 ct);
            }
            record.BranchName = branch.Name;

            if (entry.Entity is AttendanceSession session)
            {
                session.Timezone = db.AttendanceRegularizationRequests.Local
                                     .FirstOrDefault(r => r.ResultingSessionId == session.Id)?.Timezone ??
                                   branch.Timezone ?? organization.Timezone;
            }
        }
    }

    private static async Task<DateOnly> CoveredEndAsync(AppDbContext db, PaySlip slip, CancellationToken ct)
    {
        var employee = db.Employees.Local.FirstOrDefault(e => e.Id == slip.EmployeeId) ??
                       await db.Employees.AsNoTracking().SingleAsync(e => e.Id == slip.EmployeeId, ct);

        return employee.ExitDate.HasValue && employee.ExitDate < slip.PayPeriodEnd
                   ? employee.ExitDate.Value
                   : slip.PayPeriodEnd;
    }
}