using Seyal.Data;
using Seyal.Domain.Entities;

namespace Seyal.Domain.Services;

public interface IEmployeeAssignmentService
{
    Task<DateOnly> TodayAsync(Guid organizationId, CancellationToken ct = default);

    Task<EmployeeAssignment?> ResolveAsync(Guid organizationId,
                                           Guid employeeId,
                                           DateOnly date,
                                           CancellationToken ct = default);

    Task<EmployeeAssignment?> ResolveForOnboardingAsync(Guid organizationId,
                                                        Guid employeeId,
                                                        DateOnly date,
                                                        CancellationToken ct = default);

    Task LockAsync(Guid organizationId, Guid employeeId, CancellationToken ct = default);
}

public class EmployeeAssignmentService(AppDbContext db, TimeProvider clock) : IEmployeeAssignmentService
{
    public async Task<DateOnly> TodayAsync(Guid organizationId, CancellationToken ct = default)
    {
        var timezone = await db.Organizations.AsNoTracking().Where(c => c.Id == organizationId)
                               .Select(c => c.Timezone).SingleAsync(ct);

        return DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTime(clock.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById(timezone)).DateTime);
    }

    public Task<EmployeeAssignment?> ResolveAsync(Guid organizationId,
                                                  Guid employeeId,
                                                  DateOnly date,
                                                  CancellationToken ct = default)
        => db.EmployeeAssignments.IgnoreQueryFilters(["SoftDelete"]).AsNoTracking().Include(a => a.Branch)
             .Include(a => a.Department)
             .Include(a => a.Designation).Include(a => a.Shift).Include(a => a.WorkWeekProfile)
             .SingleOrDefaultAsync(
                 a => a.OrganizationId == organizationId &&
                      a.EmployeeId == employeeId &&
                      a.CancelledAt == null &&
                      a.EffectiveFrom <= date &&
                      (a.EffectiveTo == null || date < a.EffectiveTo),
                 ct);

    public async Task<EmployeeAssignment?> ResolveForOnboardingAsync(Guid organizationId,
                                                                     Guid employeeId,
                                                                     DateOnly date,
                                                                     CancellationToken ct = default)
    {
        var active = await ResolveAsync(organizationId, employeeId, date, ct);

        if (active != null)
            return active;

        return await db.EmployeeAssignments.AsNoTracking().Include(a => a.Branch)
                       .SingleOrDefaultAsync(
                           a => a.OrganizationId == organizationId &&
                                a.EmployeeId == employeeId &&
                                a.CancelledAt == null &&
                                date < a.Employee.JoinedAt &&
                                a.EffectiveFrom == a.Employee.JoinedAt,
                           ct);
    }

    public Task LockAsync(Guid organizationId, Guid employeeId, CancellationToken ct = default)
        => db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM \"Employees\" WHERE \"Id\" = {employeeId} AND \"OrganizationId\" = {organizationId} FOR UPDATE",
            ct);
}