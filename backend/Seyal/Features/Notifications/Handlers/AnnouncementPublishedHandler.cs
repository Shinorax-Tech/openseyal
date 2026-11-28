using System.Net;
using Seyal.Data;
using Seyal.Domain.Entities.Notifications;
using Seyal.Domain.Enums;
using Seyal.Features.Announcements;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Services;

namespace Seyal.Features.Notifications.Handlers;

public sealed class AnnouncementPublishedHandler(IServiceScopeFactory scopes,
                                                 ILogger<AnnouncementPublishedHandler> logger)
    : IEventHandler<AnnouncementPublishedEvent>
{
    public async Task HandleAsync(AnnouncementPublishedEvent ev, CancellationToken ct)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.CurrentOrganizationId = ev.OrganizationId;
            var audience = scope.ServiceProvider.GetRequiredService<AnnouncementAudienceService>();
            var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
            var queue = scope.ServiceProvider.GetRequiredService<IAnnouncementNotificationQueue>();
            var preferences = scope.ServiceProvider.GetRequiredService<INotificationResolverService>();
            var rendering = scope.ServiceProvider.GetRequiredService<ITemplateRenderingService>();
            var inbox = scope.ServiceProvider.GetRequiredService<IInAppNotificationService>();
            var now = clock.GetUtcNow().UtcDateTime;
            var a = await db.Announcements.AsNoTracking()
                            .Include(a => a.AudienceGroups).ThenInclude(g => g.BranchTargets)
                            .Include(a => a.AudienceGroups).ThenInclude(g => g.DepartmentTargets)
                            .Include(a => a.AudienceGroups).ThenInclude(g => g.DesignationTargets)
                            .SingleOrDefaultAsync(
                                a => a.Id == ev.AnnouncementId &&
                                     a.Status == AnnouncementStatus.Published &&
                                     a.PublishedAt <= now &&
                                     (a.ExpiresAt == null || a.ExpiresAt > now),
                                ct);

            if (a == null)
                return;

            var (category, actionUrl) = NotificationTarget.Presentation(
                NotificationEventType.AnnouncementPublished,
                a.Id);
            var recipients = await audience.RecipientsAsync(
                                 AnnouncementAudienceService.Input(a),
                                 a.AuthorEmployeeId,
                                 ct);
            Guid? after = null;

            while (true)
            {
                var lastRecipientId = after;
                var batch = await recipients
                                  .Where(e => lastRecipientId == null ||
                                              e.Id.CompareTo(lastRecipientId.Value) > 0)
                                  .OrderBy(e => e.Id)
                                  .Select(e => new
                                  {
                                      e.Id,
                                      e.BranchId,
                                      e.User.Email,
                                      Name = e.User.FirstName + " " + e.User.LastName
                                  }).Take(200).ToListAsync(ct);

                if (batch.Count == 0)
                    break;

                var inboxRows = new List<InAppNotification>();
                var queued = new List<Func<Task>>();

                foreach (var target in batch)
                {
                    var enabled = await preferences.ResolvePreferencesAsync(
                                      ev.OrganizationId,
                                      target.Id,
                                      target.BranchId,
                                      NotificationEventType.AnnouncementPublished,
                                      ct);

                    var payload = new
                    {
                        a.Title,
                        AnnouncementId = a.Id.ToString(),
                        RequiresAcknowledgment = a.RequiresAcknowledgment.ToString()
                    };

                    if (enabled.GetValueOrDefault(NotificationChannel.InApp))
                    {
                        var content = await rendering.RenderAsync(
                                          ev.OrganizationId,
                                          target.BranchId,
                                          NotificationEventType.AnnouncementPublished,
                                          NotificationChannel.InApp,
                                          payload,
                                          ct);
                        inboxRows.Add(
                            new()
                            {
                                OrganizationId = ev.OrganizationId, EmployeeId = target.Id, BranchId = target.BranchId,
                                ActorEmployeeId = a.AuthorEmployeeId,
                                EventType = NotificationEventType.AnnouncementPublished,
                                Category = category, Title = content.Subject,
                                Body = content.Body,
                                EntityType = "Announcement", EntityId = a.Id, ActionUrl = actionUrl,
                                ExpiresAt = a.ExpiresAt, DeduplicationKey = $"announcement:{a.Id}",
                                Priority = a.Priority switch
                                {
                                    AnnouncementPriority.Urgent => NotificationPriority.Urgent,
                                    AnnouncementPriority.High => NotificationPriority.High,
                                    _ => NotificationPriority.Normal
                                }
                            });
                    }

                    if (enabled.GetValueOrDefault(NotificationChannel.Email))
                    {
                        var content = await rendering.RenderAsync(
                                          ev.OrganizationId,
                                          target.BranchId,
                                          NotificationEventType.AnnouncementPublished,
                                          NotificationChannel.Email,
                                          payload with { Title = WebUtility.HtmlEncode(payload.Title) },
                                          ct);
                        queued.Add(() => queue.EmailAsync(
                            new()
                            {
                                ToEmail = target.Email, ToName = target.Name, Subject = content.Subject,
                                Body = content.Body
                            }));
                    }

                    if (enabled.GetValueOrDefault(NotificationChannel.PushApi))
                    {
                        var content = await rendering.RenderAsync(
                                          ev.OrganizationId,
                                          target.BranchId,
                                          NotificationEventType.AnnouncementPublished,
                                          NotificationChannel.PushApi,
                                          payload,
                                          ct);
                        queued.Add(() => queue.PushAsync(
                            new()
                            {
                                OrganizationId = ev.OrganizationId, EmployeeId = target.Id, Subject = content.Subject,
                                Body = content.Body,
                                TargetUrl = actionUrl
                            }));
                    }
                }
                await inbox.WriteAsync(inboxRows, ct);
                foreach (var send in queued)
                    await send();
                after = batch[^1].Id;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Announcement notification dispatch failed for {AnnouncementId}", ev.AnnouncementId);
        }
    }
}