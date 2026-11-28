using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Notifications;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Jobs;
using Seyal.Features.Notifications.Models;
using Seyal.Features.Notifications.Services;

namespace Seyal.Features.Notifications.Handlers;

/// <summary>
/// The core dispatcher for all system notifications.
/// Handles preference resolution, template rendering, and job queueing automatically.
/// </summary>
public abstract class BaseNotificationHandler<TEvent>(IServiceScopeFactory scopeFactory,
                                                      ILogger<BaseNotificationHandler<TEvent>> logger)
    : IEventHandler<TEvent> where TEvent : IEvent
{
    /// <summary>
    /// Specifies which Notification Event Type this handler represents.
    /// </summary>
    protected abstract NotificationEventType EventType { get; }

    public async Task HandleAsync(TEvent eventModel, CancellationToken ct)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var resolverService = scope.ServiceProvider.GetRequiredService<INotificationResolverService>();
            var renderingService = scope.ServiceProvider.GetRequiredService<ITemplateRenderingService>();

            if (eventModel is IBranchNotificationEvent organizationEvent)
                dbContext.CurrentOrganizationId = organizationEvent.OrganizationId;
            var targets = await GetTargetsAsync(dbContext, eventModel, ct);

            if (targets.Count == 0)
                return;

            var destination = await NotificationTarget.ResolveAsync(dbContext, eventModel, EventType, ct);

            var inboxRows = new List<InAppNotification>();
            var queued = new List<ICommand>();

            foreach (var target in targets)
            {
                var recipient = destination.ForRecipient(eventModel, target.EmployeeId);
                var branchId = eventModel is IBranchNotificationEvent branchEvent
                                   ? branchEvent.BranchId == Guid.Empty ? null : branchEvent.BranchId
                                   : target.BranchId;

                // Resolve Preferences (Branch Overrides -> Employee Prefs -> System Default)
                var preferences = await resolverService.ResolvePreferencesAsync(
                                      target.OrganizationId,
                                      target.EmployeeId,
                                      branchId,
                                      EventType,
                                      ct);

                // If all channels are disabled for this user, skip entirely to save DB/Rendering cost
                if (preferences.Values.All(enabled => !enabled))
                    continue;

                // Build the Template Context Payload
                var payload = await GetTemplatePayloadAsync(dbContext, eventModel, target, ct);

                if (preferences.GetValueOrDefault(NotificationChannel.InApp))
                {
                    var content = await renderingService.RenderAsync(
                                      target.OrganizationId,
                                      branchId,
                                      EventType,
                                      NotificationChannel.InApp,
                                      payload,
                                      ct);
                    inboxRows.Add(
                        new()
                        {
                            OrganizationId = target.OrganizationId, EmployeeId = target.EmployeeId, BranchId = branchId,
                            EventType = EventType, Category = recipient.Category, Title = content.Subject,
                            Body = content.Body, ActionUrl = recipient.ActionUrl, EntityType = recipient.EntityType,
                            EntityId = recipient.EntityId, ActorEmployeeId = recipient.ActorEmployeeId,
                            DeduplicationKey = recipient.DeduplicationKey ??
                                               (eventModel is BranchNotificationEvent delivery
                                                    ? $"event:{delivery.DeliveryId}"
                                                    : null)
                        });
                }

                // Dispatch Email
                if (preferences.GetValueOrDefault(NotificationChannel.Email))
                {
                    var emailContent = await renderingService.RenderAsync(
                                           target.OrganizationId,
                                           branchId,
                                           EventType,
                                           NotificationChannel.Email,
                                           payload,
                                           ct);

                    queued.Add(
                        new SendEmailCommand
                        {
                            ToEmail = target.Email,
                            ToName = target.FullName,
                            Subject = emailContent.Subject,
                            Body = emailContent.Body
                        });
                }

                // Dispatch Push API
                if (preferences.GetValueOrDefault(NotificationChannel.PushApi))
                {
                    var pushContent = await renderingService.RenderAsync(
                                          target.OrganizationId,
                                          branchId,
                                          EventType,
                                          NotificationChannel.PushApi,
                                          payload,
                                          ct);

                    queued.Add(
                        new SendPushCommand
                        {
                            OrganizationId = target.OrganizationId,
                            EmployeeId = target.EmployeeId,
                            Subject = pushContent.Subject,
                            Body = pushContent.Body,
                            TargetUrl = recipient.ActionUrl
                        });
                }
            }

            if (inboxRows.Count > 0)
                await scope.ServiceProvider.GetRequiredService<IInAppNotificationService>().WriteAsync(inboxRows, ct);

            foreach (var command in queued)
                await command.QueueJobAsync(ct: ct);
        }
        catch (Exception ex)
        {
            // We catch and log here so that if one event dispatcher fails, 
            // it doesn't crash the entire FastEndpoints Event Bus thread.
            logger.LogError(ex, "Failed to process notifications for event {EventName}", typeof(TEvent).Name);
        }
    }

    /// <summary>
    /// Queries the database to determine who should receive this notification.
    /// </summary>
    protected abstract Task<List<TargetUser>> GetTargetsAsync(AppDbContext dbContext, TEvent ev, CancellationToken ct);

    /// <summary>Resolves an employee using the event's captured branch for notification routing.</summary>
    protected static async Task<List<TargetUser>> TargetSingleEmployeeAsync(AppDbContext dbContext,
                                                                            Guid employeeId,
                                                                            Guid? branchId,
                                                                            CancellationToken ct)
    {
        var employee = await dbContext.Employees
                                      .Include(e => e.User)
                                      .AsNoTracking()
                                      .FirstOrDefaultAsync(e => e.Id == employeeId, ct);

        if (employee == null)
            return [];

        return
        [
            new(
                employee.OrganizationId,
                employee.Id,
                branchId,
                employee.User.Email,
                $"{employee.User.FirstName} {employee.User.LastName}")
        ];
    }

    /// <summary>Resolves supervisors and HR managers with global or matching branch roles, deduplicated by employee.</summary>
    protected static async Task<List<TargetUser>> TargetSupervisorsAndHrManagersAsync(AppDbContext dbContext,
        Guid employeeId,
        Guid organizationId,
        Guid branchId,
        CancellationToken ct)
    {
        var employee = await dbContext.Employees
                                      .Include(e => e.User)
                                      .AsNoTracking()
                                      .FirstOrDefaultAsync(e => e.Id == employeeId, ct);

        if (employee == null)
            return [];

        var targetIds = new HashSet<Guid>();

        if (await dbContext.EmployeeSupervisors.AnyAsync(s => s.EmployeeId == employee.Id, ct))
        {
            targetIds.UnionWith(
                await dbContext.EmployeeSupervisors.Where(s => s.EmployeeId == employee.Id).Select(s => s.SupervisorId)
                               .ToListAsync(ct));
        }

        var hrUserRoles = await dbContext.UserRoles
                                         .Include(ur => ur.User).ThenInclude(u => u.Employee)
                                         .Where(ur => ur.Role.OrganizationId == organizationId &&
                                                      (ur.BranchId == null || ur.BranchId == branchId) &&
                                                      ur.Role.Name == AppRoles.HrManager &&
                                                      ur.User.Employee != null)
                                         .AsNoTracking()
                                         .ToListAsync(ct);

        foreach (var ur in hrUserRoles)
            targetIds.Add(ur.User.Employee!.Id);

        if (targetIds.Count == 0)
            return [];

        var targets = await dbContext.Employees
                                     .Include(e => e.User)
                                     .Where(e => targetIds.Contains(e.Id))
                                     .Select(e =>
                                         new TargetUser(
                                             e.OrganizationId,
                                             e.Id,
                                             e.BranchId,
                                             e.User.Email,
                                             $"{e.User.FirstName} {e.User.LastName}"))
                                     .ToListAsync(ct);

        return targets;
    }

    /// <summary>
    /// Builds the dynamic data payload that will be merged into the Fluid templates.
    /// </summary>
    protected abstract Task<object> GetTemplatePayloadAsync(AppDbContext dbContext,
                                                            TEvent ev,
                                                            TargetUser target,
                                                            CancellationToken ct);
}