using System.Text.Json;
using Quartz;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common;

namespace Seyal.Features.BackgroundJobs;

[DisallowConcurrentExecution]
public class EmployeeStatusTransitionJob(IServiceScopeFactory scopes,
                                         ILogger<EmployeeStatusTransitionJob> logger,
                                         TimeProvider clock) : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        Guid.TryParse(context.MergedJobDataMap.GetString("OrganizationId"), out var targetOrganization);
        using var discovery = scopes.CreateScope();
        var database = discovery.ServiceProvider.GetRequiredService<AppDbContext>();
        var organizations = await database.Employees.IgnoreQueryFilters().AsNoTracking()
                                          .Where(e => (targetOrganization == Guid.Empty ||
                                                       e.OrganizationId == targetOrganization) &&
                                                      e.DeletedAt == null &&
                                                      ((e.Status == EmployeeStatus.Active && e.ExitDate < today) ||
                                                       (e.Status == EmployeeStatus.Inactive && e.JoinedAt <= today)))
                                          .Select(e => e.OrganizationId).Distinct().ToListAsync(cancellationToken);

        foreach (var organizationId in organizations)
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.CurrentOrganizationId = organizationId;
            var exiting = await db.Employees.Where(e => e.Status == EmployeeStatus.Active &&
                                                        e.ExitDate < today &&
                                                        !db.ResignationRequests.Active()
                                                           .Any(r
                                                               => r.EmployeeId == e.Id &&
                                                                  r.Status == ResignationStatus.Pending))
                                  .Select(e => e.Id).ToListAsync(cancellationToken);

            foreach (var employeeId in exiting)
            {
                await using var item = BatchSaveHelper.CreateItemContext(db);
                item.ResignationWorkflowMutation = true; // Approved exits only; the job never changes an exit date.
                var employee = await item.Employees.SingleAsync(e => e.Id == employeeId, cancellationToken);
                employee.Status = EmployeeStatus.Separated;
                Audit(item, employee, EmployeeStatus.Active, EmployeeStatus.Separated);

                await item.SaveChangesAsync(cancellationToken);
            }
            var joining = await db.Employees.Where(e => e.Status == EmployeeStatus.Inactive &&
                                                        e.JoinedAt <= today &&
                                                        (e.ExitDate == null || e.ExitDate >= today) &&
                                                        !db.ResignationRequests.Active()
                                                           .Any(r => r.EmployeeId == e.Id))
                                  .OrderBy(e => e.JoinedAt).ThenBy(e => e.Id).Select(e => e.Id)
                                  .ToListAsync(cancellationToken);

            foreach (var employeeId in joining)
            {
                await using var item = BatchSaveHelper.CreateItemContext(db);
                var employee = await item.Employees.SingleAsync(e => e.Id == employeeId, cancellationToken);
                employee.Status = EmployeeStatus.Active;
                Audit(item, employee, EmployeeStatus.Inactive, EmployeeStatus.Active);

                await item.SaveChangesAsync(cancellationToken);
            }
        }
    }

    private static void Audit(AppDbContext db, Employee employee, EmployeeStatus oldStatus, EmployeeStatus newStatus)
        => db.AuditLogs.Add(
            new()
            {
                OrganizationId = employee.OrganizationId, EntityType = nameof(Employee),
                EntityId = employee.Id.ToString(),
                ActionType = AuditActionType.Updated, Summary = "Scheduled employee status transition",
                Changes = JsonSerializer.Serialize(
                    new { Status = new { Old = oldStatus.ToString(), New = newStatus.ToString() } })
            });
}