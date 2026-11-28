using System.Text.Json;
using System.Transactions;
using Seyal.Data;
using Seyal.Domain.Entities.Notifications;
using Seyal.Features.Announcements;
using StackExchange.Redis;

namespace Seyal.Features.Notifications.Services;

public interface IInAppNotificationService
{
    Task WriteAsync(IReadOnlyCollection<InAppNotification> notifications, CancellationToken ct);
}

public sealed class InAppNotificationService(AppDbContext db, InboxRealtime realtime, TimeProvider clock)
    : IInAppNotificationService
{
    public async Task WriteAsync(IReadOnlyCollection<InAppNotification> notifications, CancellationToken ct)
    {
        if (notifications.Count == 0)
            return;

        if (db.Database.CurrentTransaction != null || Transaction.Current != null)
            throw new InvalidOperationException("Inbox delivery requires a committed source transaction.");

        if (notifications.Any(n => n.OrganizationId != db.CurrentOrganizationId))
            throw new InvalidOperationException("Inbox recipients must belong to the active organization.");

        // Match the announcement receipt lock so a receipt can land before or after fan-out.
        var announcementIds = notifications.Where(n => n.EntityType == "Announcement" && n.EntityId.HasValue)
                                           .Select(n => n.EntityId!.Value).Distinct().Order().ToArray();
        await using var tx = announcementIds.Length == 0 ? null : await db.Database.BeginTransactionAsync(ct);
        foreach (var announcementId in announcementIds)
            await AnnouncementService.LockAsync(db, announcementId, ct);

        var json = JsonSerializer.Serialize(
            notifications.Select(n => new
            {
                n.Id, n.OrganizationId, n.EmployeeId, n.BranchId,
                EventType = n.EventType.ToString(), Category = n.Category.ToString(), Priority = n.Priority.ToString(),
                n.Title, n.Body, n.ActionUrl, n.EntityType, n.EntityId, n.ActorEmployeeId,
                n.MetadataJson, n.DeduplicationKey, n.ExpiresAt
            }));
        var now = clock.GetUtcNow().UtcDateTime;
        var inserted = await db.Database.SqlQuery<Guid>(
                           $"""
                            INSERT INTO "InAppNotifications" (
                                "Id", "OrganizationId", "EmployeeId", "BranchId", "EventType", "Category", "Priority",
                                "Title", "Body", "ActionUrl", "EntityType", "EntityId", "ActorEmployeeId",
                                "MetadataJson", "DeduplicationKey", "ExpiresAt", "CreatedAt", "UpdatedAt", "ReadAt", "SeenAt")
                            SELECT "Id", "OrganizationId", "EmployeeId", "BranchId", "EventType", "Category", "Priority",
                                "Title", "Body", "ActionUrl", "EntityType", "EntityId", "ActorEmployeeId",
                                "MetadataJson"::jsonb, "DeduplicationKey", "ExpiresAt", {now}, {now}, receipt."PreviouslyReadAt",
                                receipt."PreviouslyReadAt"
                            FROM jsonb_to_recordset({json}::jsonb) AS n(
                                "Id" uuid, "OrganizationId" uuid, "EmployeeId" uuid, "BranchId" uuid,
                                "EventType" text, "Category" text, "Priority" text, "Title" text, "Body" text,
                                "ActionUrl" text, "EntityType" text, "EntityId" uuid, "ActorEmployeeId" uuid,
                                "MetadataJson" text, "DeduplicationKey" text, "ExpiresAt" timestamptz)
                            LEFT JOIN LATERAL (
                                SELECT r."ReadAt" AS "PreviouslyReadAt"
                                FROM "AnnouncementReceipts" r
                                WHERE n."EntityType" = 'Announcement' AND r."AnnouncementId" = n."EntityId"
                                    AND r."OrganizationId" = n."OrganizationId" AND r."EmployeeId" = n."EmployeeId"
                            ) receipt ON true
                            ON CONFLICT ("OrganizationId", "EmployeeId", "DeduplicationKey")
                                WHERE "DeduplicationKey" IS NOT NULL DO NOTHING
                            RETURNING "Id" AS "Value"
                            """).ToListAsync(ct);

        if (tx != null)
            await tx.CommitAsync(ct);

        var ids = inserted.ToHashSet();
        await Task.WhenAll(
            notifications.Where(n => ids.Contains(n.Id))
                         .Select(n => realtime.PublishAsync(
                             n.OrganizationId,
                             n.EmployeeId,
                             "notification.created",
                             n.Id)));
    }
}

public sealed class InboxRealtime(IConnectionMultiplexer redis, ILogger<InboxRealtime> logger)
{
    public static RedisChannel Channel(Guid organizationId, Guid employeeId)
        => RedisChannel.Literal($"seyal:notif:realtime:{organizationId}:{employeeId}");

    public async Task PublishAsync(Guid organizationId, Guid employeeId, string eventName, Guid? notificationId = null)
    {
        try
        {
            await redis.GetSubscriber().PublishAsync(
                Channel(organizationId, employeeId),
                JsonSerializer.Serialize(new Signal(eventName, notificationId)));
        }
        catch (RedisException ex)
        {
            logger.LogWarning(ex, "Failed to publish inbox update for employee {EmployeeId}", employeeId);
        }
    }

    public sealed record Signal(string Event, Guid? NotificationId);
}