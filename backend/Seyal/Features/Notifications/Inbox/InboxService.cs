using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Seyal.Data;
using Seyal.Domain.Entities.Notifications;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Notifications.Services;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Notifications.Inbox;

public sealed class InboxService(AppDbContext db,
                                 ICurrentUserService user,
                                 TimeProvider clock,
                                 IStorageService storage,
                                 InboxRealtime realtime)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private Guid EmployeeId => user.EmployeeId!.Value;

    private IQueryable<InAppNotification> Visible(DateTime now, bool includeArchived = false)
        => Visible(db, EmployeeId, now, includeArchived);

    internal static IQueryable<InAppNotification> Visible(AppDbContext db,
                                                          Guid employeeId,
                                                          DateTime now,
                                                          bool includeArchived = false)
        => db.InAppNotifications.Where(n => n.EmployeeId == employeeId &&
                                            (n.ExpiresAt == null || n.ExpiresAt > now) &&
                                            (includeArchived || n.ArchivedAt == null));

    private static IGridifyMapper<InAppNotification> Mapper()
        => new GridifyMapper<InAppNotification>()
           .AddMap("isRead", n => n.ReadAt != null).AddMap("category", n => n.Category)
           .AddMap("priority", n => n.Priority).AddMap("eventType", n => n.EventType)
           .AddMap("entityType", n => n.EntityType);

    public async Task<InboxListResponse> ListAsync(InboxListRequest request, CancellationToken ct)
    {
        if (request.PageSize is < 0 or > 100)
            throw new ApiException(400, "PageSize must be between 1 and 100.");

        var pageSize = request.PageSize == 0 ? 20 : request.PageSize;
        var now = Now;
        var query = Visible(now, request.IncludeArchived).AsNoTracking();

        try
        {
            query = query.ApplyFiltering(request.Filter, Mapper());
            var count = await query.CountAsync(ct);

            if (request.Before != null)
            {
                var cursor = DecodeCursor(request.Before);
                query = query.Where(n => n.CreatedAt < cursor.CreatedAt ||
                                         (n.CreatedAt == cursor.CreatedAt && n.Id.CompareTo(cursor.Id) < 0));
            }

            var batch = await query.OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
                                   .Take(pageSize + 1).ToArrayAsync(ct);
            var rows = batch.Take(pageSize).ToArray();
            var hasMore = batch.Length > pageSize;
            var olderCursor = hasMore
                                  ? WebEncoders.Base64UrlEncode(
                                      JsonSerializer.SerializeToUtf8Bytes(new Cursor(rows[^1].CreatedAt, rows[^1].Id)))
                                  : null;
            var counts = await ReadCountsAsync(Visible(now), ct);

            return new(count, counts.UnreadCount, counts.UnseenCount, await MapAsync(rows, ct), hasMore, olderCursor);
        }
        catch (Exception ex) when (ex is GridifyFilteringException or
                                         GridifyMapperException or
                                         GridifyQueryException or
                                         FormatException or
                                         ArgumentException)
        {
            throw new ApiException(400, "Invalid inbox filter.");
        }
    }

    public async Task<InboxSummary> SummaryAsync(CancellationToken ct)
    {
        var categories = await Visible(Now).GroupBy(n => n.Category)
                                           .Select(g => new
                                           {
                                               Category = g.Key,
                                               Unread = g.Count(n => n.ReadAt == null),
                                               Unseen = g.Count(n => n.SeenAt == null),
                                               Latest = g.Max(n => n.CreatedAt)
                                           })
                                           .ToListAsync(ct);

        return new(
            categories.Sum(c => c.Unread),
            categories.Sum(c => c.Unseen),
            categories.Where(c => c.Unread > 0).ToDictionary(c => c.Category, c => c.Unread),
            categories.Max(c => (DateTime?)c.Latest));
    }

    internal static async Task<(int UnreadCount, int UnseenCount)> ReadCountsAsync(IQueryable<InAppNotification> active,
        CancellationToken ct)
    {
        var counts = await active.GroupBy(_ => 1)
                                 .Select(g => new
                                 {
                                     Unread = g.Count(n => n.ReadAt == null),
                                     Unseen = g.Count(n => n.SeenAt == null)
                                 })
                                 .SingleOrDefaultAsync(ct);

        return (counts?.Unread ?? 0, counts?.Unseen ?? 0);
    }

    public Task<InAppNotificationResponse> GetAsync(Guid id, CancellationToken ct)
        => GetAsync(id, Now, ct);

    private async Task<InAppNotificationResponse> GetAsync(Guid id, DateTime now, CancellationToken ct)
    {
        var row = await Visible(now, true).AsNoTracking().SingleOrDefaultAsync(n => n.Id == id, ct) ??
                  throw new ApiException(404, "Notification not found.");

        return (await MapAsync([row], ct))[0];
    }

    public async Task<InAppNotificationResponse> SetReadAsync(Guid id, bool read, CancellationToken ct)
    {
        var now = Now;
        var changed = await UpdateReadAsync(Visible(now).Where(n => n.Id == id), read, now, ct);
        if (changed > 0)
            await PublishAsync("notification.updated", id);
        var response = await GetAsync(id, now, ct);

        if (response.ArchivedAt != null && changed == 0)
            throw new ApiException(404, "Notification not found.");

        return response;
    }

    private static Task<int> UpdateReadAsync(IQueryable<InAppNotification> query,
                                             bool read,
                                             DateTime now,
                                             CancellationToken ct)
        => read
               ? query.Where(n => n.ReadAt == null || n.SeenAt == null).ExecuteUpdateAsync(
                   s => s
                        .SetProperty(n => n.ReadAt, n => n.ReadAt ?? now)
                        .SetProperty(n => n.SeenAt, n => n.SeenAt ?? now)
                        .SetProperty(n => n.UpdatedAt, now),
                   ct)
               : query.Where(n => n.ReadAt != null).ExecuteUpdateAsync(
                   s => s
                        .SetProperty(n => n.ReadAt, (DateTime?)null)
                        .SetProperty(n => n.UpdatedAt, now),
                   ct);

    public async Task ArchiveAsync(Guid id, string ifMatch, CancellationToken ct)
    {
        if (!ConcurrencyTokenHelper.TryParseHeader(ifMatch, out var token))
            throw new ApiException(400, "Invalid If-Match token.");

        var now = Now;
        var query = Visible(now, true).Where(n => n.Id == id);
        var changed = await query.Where(n => n.ArchivedAt == null && n.xmin == token).ExecuteUpdateAsync(
                          s => s
                               .SetProperty(n => n.ArchivedAt, now)
                               .SetProperty(n => n.ReadAt, n => n.ReadAt ?? now)
                               .SetProperty(n => n.SeenAt, n => n.SeenAt ?? now)
                               .SetProperty(n => n.UpdatedAt, now),
                          ct);

        if (changed > 0)
        {
            await PublishAsync("notification.updated", id);

            return;
        }

        var row = await query.AsNoTracking().SingleOrDefaultAsync(ct) ??
                  throw new ApiException(404, "Notification not found.");

        if (row.xmin != token)
            throw new ApiException(412, "The notification changed. Refresh and retry.");
    }

    public async Task<InboxBulkResponse> ReadAllAsync(InboxBulkRequest request, CancellationToken ct)
    {
        var now = Now;
        var query = Before(request.UpTo, request.Category, now);
        if (request.EntityType != null)
            query = query.Where(n => n.EntityType == request.EntityType);
        if (request.EntityId != null)
            query = query.Where(n => n.EntityId == request.EntityId);

        return await BulkResultAsync(await UpdateReadAsync(query, true, now, ct), now, ct);
    }

    public async Task<InboxBulkResponse> SeenAsync(InboxSeenRequest request, CancellationToken ct)
    {
        var now = Now;
        var updated = await Before(request.UpTo, null, now).Where(n => n.SeenAt == null).ExecuteUpdateAsync(
                          s => s
                               .SetProperty(n => n.SeenAt, now).SetProperty(n => n.UpdatedAt, now),
                          ct);

        return await BulkResultAsync(updated, now, ct);
    }

    public async Task<InboxArchiveReadResponse> ArchiveReadAsync(InboxArchiveReadRequest request, CancellationToken ct)
    {
        var now = Now;
        var updated = await Before(request.UpTo, request.Category, now).Where(n => n.ReadAt != null)
                                                                       .ExecuteUpdateAsync(
                                                                           s => s.SetProperty(n => n.ArchivedAt, now)
                                                                               .SetProperty(n => n.UpdatedAt, now),
                                                                           ct);
        var result = await BulkResultAsync(updated, now, ct);

        return new(updated, result.UnreadCount, result.UnseenCount);
    }

    public async Task<BatchOperationResponse> BatchReadAsync(InboxBatchReadRequest request, CancellationToken ct)
    {
        var items = request.Items;

        if (items == null || items.Count == 0 || items.Count > 500)
            throw new ApiException(400, "Send between 1 and 500 items.");

        var response = new BatchOperationResponse { TotalProcessed = items.Count };
        var valid = new Dictionary<Guid, (int Index, bool IsRead)>();

        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];

            if (item == null || item.Id == Guid.Empty || !valid.TryAdd(item.Id, (index, item.IsRead)))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = index, Status = 400,
                        Errors = new() { ["id"] = ["A unique notification ID is required."] }
                    });
            }
        }

        if (valid.Count == 0)
            return response;

        var now = Now;
        var validIds = valid.Keys.ToArray();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Lock in the same order when two tabs batch opposing changes to overlapping rows.
        await db.Database.ExecuteSqlAsync(
            $"""
             SELECT "Id" FROM "InAppNotifications"
             WHERE "OrganizationId" = {user.OrganizationId!.Value} AND "EmployeeId" = {EmployeeId} AND "Id" = ANY({validIds})
             AND "ArchivedAt" IS NULL AND ("ExpiresAt" IS NULL OR "ExpiresAt" > {now})
             ORDER BY "Id" FOR UPDATE
             """,
            ct);
        var active = Visible(now);
        var changed = 0;

        foreach (var group in valid.GroupBy(pair => pair.Value.IsRead))
        {
            var ids = group.Select(pair => pair.Key).ToArray();
            changed += await UpdateReadAsync(active.Where(n => ids.Contains(n.Id)), group.Key, now, ct);
        }

        var tokens = await active.Where(n => validIds.Contains(n.Id))
                                 .ToDictionaryAsync(n => n.Id, n => n.xmin, ct);
        await transaction.CommitAsync(ct);

        foreach (var (id, entry) in valid)
        {
            if (tokens.TryGetValue(id, out var token))
            {
                response.Successful.Add(
                    new()
                    {
                        Index = entry.Index, Id = id, Status = 200, ConcurrencyToken = token.ToString()
                    });
            }
            else
            {
                response.Failed.Add(
                    new()
                    {
                        Index = entry.Index, Status = 404, Errors = new() { ["id"] = ["Notification not found."] }
                    });
            }
        }

        response.Failed.Sort((left, right) => left.Index.CompareTo(right.Index));
        if (changed > 0)
            await PublishAsync("inbox.synced");

        return response;
    }

    private IQueryable<InAppNotification> Before(DateTimeOffset? upTo, NotificationCategory? category, DateTime now)
    {
        if (category.HasValue && !Enum.IsDefined(category.Value))
            throw new ApiException(400, "Invalid notification category.");

        var cutoff = upTo?.UtcDateTime ?? now;

        return Visible(now).Where(n => n.CreatedAt <= cutoff && (category == null || n.Category == category));
    }

    private async Task<InboxBulkResponse> BulkResultAsync(int updated, DateTime now, CancellationToken ct)
    {
        if (updated > 0)
            await PublishAsync("inbox.synced");
        var counts = await ReadCountsAsync(Visible(now), ct);

        return new(updated, counts.UnreadCount, counts.UnseenCount);
    }

    private Task PublishAsync(string eventName, Guid? id = null)
        => realtime.PublishAsync(user.OrganizationId!.Value, EmployeeId, eventName, id);

    private async Task<InAppNotificationResponse[]> MapAsync(InAppNotification[] rows, CancellationToken ct)
    {
        var ids = rows.Select(r => r.ActorEmployeeId).OfType<Guid>().Distinct().ToArray();
        var actors = ids.Length == 0
                         ? new()
                         : await db.Employees
                                   .IgnoreQueryFilters(["SoftDelete"]).AsNoTracking()
                                   .Where(e => ids.Contains(e.Id))
                                   .Select(e => new
                                   {
                                       e.Id,
                                       Actor = new InboxActor(
                                           e.User.FirstName + " " + e.User.LastName,
                                           e.ProfileImage != null &&
                                           e.ProfileImage.DeletedAt == null
                                               ? e.ProfileImage.ObjectKey
                                               : null)
                                   })
                                   .ToDictionaryAsync(e => e.Id, e => e.Actor, ct);

        return rows.Select(n =>
        {
            var actor = n.ActorEmployeeId is { } actorId ? actors.GetValueOrDefault(actorId) : null;

            return new InAppNotificationResponse(
                n.Id,
                n.EventType,
                n.Category,
                n.Priority,
                n.Title,
                n.Body,
                n.ActionUrl,
                n.EntityType,
                n.EntityId,
                n.ActorEmployeeId,
                actor?.Name.Trim(),
                storage.GetPublicUrl(actor?.Image),
                n.MetadataJson,
                n.CreatedAt,
                n.SeenAt,
                n.ReadAt,
                n.ArchivedAt,
                n.ExpiresAt,
                n.xmin.ToString());
        }).ToArray();
    }

    private static Cursor DecodeCursor(string value)
    {
        try
        {
            if (value.Length > 512)
                throw new FormatException();

            var cursor = JsonSerializer.Deserialize<Cursor>(WebEncoders.Base64UrlDecode(value));

            if (cursor == null ||
                cursor.Id == Guid.Empty ||
                cursor.CreatedAt.Kind != DateTimeKind.Utc ||
                cursor.CreatedAt == default ||
                cursor.CreatedAt.Ticks % 10 != 0)
                throw new FormatException();

            return cursor;
        }
        catch (Exception ex) when (ex is FormatException or JsonException or ArgumentException)
        {
            throw new ApiException(400, "Invalid Before cursor.");
        }
    }

    private sealed record InboxActor(string Name, string? Image);

    private sealed record Cursor(DateTime CreatedAt, Guid Id);
}