using Seyal.Domain.Entities;
using Seyal.Domain.Enums;

namespace Seyal.Data;

/// <summary>Protects workflow-owned exit data, including writes from existing administrative endpoints.</summary>
public static class ResignationIntegrity
{
    public static IQueryable<ResignationRequest> Active(this IQueryable<ResignationRequest> query)
        => query.Where(r => r.Status == ResignationStatus.Pending ||
                            r.Status == ResignationStatus.Approved ||
                            r.Status == ResignationStatus.WithdrawalPending);

    public static Task LockEmployeeAsync(AppDbContext db, Guid organizationId, Guid employeeId, CancellationToken ct)
        => db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM \"Employees\" WHERE \"OrganizationId\" = {organizationId} AND \"Id\" = {employeeId} AND \"DeletedAt\" IS NULL FOR UPDATE",
            ct);

    public static async Task ValidateAsync(AppDbContext db, CancellationToken ct)
    {
        var entries = db.ChangeTracker.Entries()
                        .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                        .ToArray();
        var relevant = entries.Where(e
            => e.Entity is EmployeeSeparation or LeaveRequest or WfhRequest or ResignationRequest ||
               (e.Entity is PaySlip slip && slip.EmployeeSeparationId.HasValue) ||
               (e.Entity is Employee &&
                e.State == EntityState.Modified &&
                (e.Property("ExitDate").IsModified ||
                 e.Property("Status").IsModified ||
                 e.Property("DeletedAt").IsModified))).ToArray();

        if (relevant.Length == 0)
            return;

        var employees = relevant.Select(e => (Organization: (Guid)e.Property("OrganizationId").CurrentValue!,
                                              Employee: e.Entity is Employee person
                                                            ? person.Id
                                                            : (Guid)e.Property("EmployeeId").CurrentValue!))
                                .Distinct().OrderBy(p => p.Organization).ThenBy(p => p.Employee).ToArray();

        foreach (var (organization, employee) in employees)
        {
            if (db.IsUserRequest && organization != db.CurrentOrganizationId)
                throw new ApiException(403, "Lifecycle mutations must remain within the active organization.");

            if (db.Employees.Local.Any(e => e.Id == employee && db.Entry(e).State == EntityState.Added))
                continue;

            await LockEmployeeAsync(db, organization, employee, ct);
        }

        foreach (var entry in relevant)
        {
            var linkedSeparation = entry.Entity switch
            {
                PaySlip p => p.EmployeeSeparationId,
                ResignationRequest r => r.EmployeeSeparationId,
                _ => null
            };

            if (linkedSeparation.HasValue)
            {
                var employeeId = (Guid)entry.Property("EmployeeId").CurrentValue!;
                var local = db.EmployeeSeparations.Local.FirstOrDefault(s => s.Id == linkedSeparation.Value);

                if (local != null
                        ? local.EmployeeId != employeeId
                        : !await db.EmployeeSeparations.AnyAsync(
                               s => s.Id == linkedSeparation.Value && s.EmployeeId == employeeId,
                               ct))
                    throw new ApiException(409, "The linked separation must belong to the same employee.");
            }

            if (!db.ResignationWorkflowMutation &&
                entry.Entity is Employee person &&
                entry.State == EntityState.Modified &&
                (entry.Property("ExitDate").IsModified ||
                 entry.Property("Status").IsModified ||
                 entry.Property("DeletedAt").IsModified) &&
                await db.ResignationRequests.Active().AnyAsync(r => r.EmployeeId == person.Id, ct))
                throw new ApiException(409, "An active resignation owns this employee's exit lifecycle.");

            if (!db.ResignationWorkflowMutation && entry.Entity is EmployeeSeparation separation)
            {
                if (entry.State == EntityState.Added &&
                    await db.ResignationRequests.Active().AnyAsync(r => r.EmployeeId == separation.EmployeeId, ct))
                {
                    throw new ApiException(
                        409,
                        "Resolve the active resignation before creating another separation.");
                }

                if (entry.State != EntityState.Added &&
                    await db.ResignationRequests.AnyAsync(
                        r => r.EmployeeSeparationId == separation.Id &&
                             (r.Status == ResignationStatus.Approved ||
                              r.Status == ResignationStatus.WithdrawalPending),
                        ct))
                {
                    var protectedFields = new[]
                        { "EmployeeId", "SeparationType", "NoticeDate", "LastWorkingDay", "DeletedAt" };

                    if (entry.State == EntityState.Deleted ||
                        protectedFields.Any(p => entry.Property(p).IsModified) ||
                        (!db.SettlementPaymentMutation &&
                         (entry.Property("SettlementDone").IsModified || entry.Property("SettlementDate").IsModified)))
                    {
                        throw new ApiException(
                            409,
                            "The linked resignation and payroll workflow own separation dates and settlement.");
                    }
                }
            }

            if (entry.Entity is LeaveRequest or WfhRequest && entry.State is EntityState.Added or EntityState.Modified)
            {
                var status = (RequestStatus)entry.Property("Status").CurrentValue!;

                if (status is not (RequestStatus.Pending or RequestStatus.Approved))
                    continue;

                // Check persisted state after the lock, not a potentially stale tracked Employee navigation.
                var employeeId = (Guid)entry.Property("EmployeeId").CurrentValue!;
                var exit = await db.Employees.AsNoTracking().Where(e => e.Id == employeeId).Select(e => e.ExitDate)
                                   .SingleOrDefaultAsync(ct);

                if (exit.HasValue && (DateOnly)entry.Property("EndDate").CurrentValue! > exit)
                {
                    throw new ApiException(
                        409,
                        "Leave and WFH cannot extend beyond the scheduled last working day.");
                }
            }
        }
    }
}