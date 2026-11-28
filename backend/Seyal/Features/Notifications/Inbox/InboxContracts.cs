using Seyal.Domain.Enums;

namespace Seyal.Features.Notifications.Inbox;

[ApiResource("InAppNotifications", Operations = ApiOps.Read)]
public sealed record InAppNotificationResponse([property: ApiField(Filterable = false, Sortable = false)]
                                               Guid Id,
                                               [property: ApiField(Sortable = false)] NotificationEventType EventType,
                                               [property: ApiField(Sortable = false)] NotificationCategory Category,
                                               [property: ApiField(Sortable = false)] NotificationPriority Priority,
                                               [property: ApiField(Filterable = false, Sortable = false)]
                                               string Title,
                                               [property: ApiField(Filterable = false, Sortable = false)]
                                               string Body,
                                               [property: ApiField(Filterable = false, Sortable = false)]
                                               string? ActionUrl,
                                               [property: ApiField(Sortable = false)] string? EntityType,
                                               [property: ApiField(Filterable = false, Sortable = false)]
                                               Guid? EntityId,
                                               [property: ApiField(Filterable = false, Sortable = false)]
                                               Guid? ActorEmployeeId,
                                               [property: ApiField(Filterable = false, Sortable = false)]
                                               string? ActorName,
                                               [property: ApiField(Filterable = false, Sortable = false)]
                                               string? ActorProfileImageUrl,
                                               [property: ApiField(Filterable = false, Sortable = false)]
                                               string? MetadataJson,
                                               [property: ApiField(Filterable = false, Sortable = false)]
                                               DateTime CreatedAt,
                                               [property: ApiField(Filterable = false, Sortable = false)]
                                               DateTime? SeenAt,
                                               [property: ApiField(Filterable = false, Sortable = false)]
                                               DateTime? ReadAt,
                                               [property: ApiField(Filterable = false, Sortable = false)]
                                               DateTime? ArchivedAt,
                                               [property: ApiField(Filterable = false, Sortable = false)]
                                               DateTime? ExpiresAt,
                                               [property: ApiField(Ignore = true)] string ConcurrencyToken)
{
    [ApiField(Sortable = false)]
    public bool IsRead => ReadAt != null;
}

public sealed record InboxListRequest
{
    public string? Before { get; init; }
    public string? Filter { get; init; }
    public bool IncludeArchived { get; init; }
    public int PageSize { get; init; }
}

public sealed record InboxListResponse(int Count,
                                       int UnreadCount,
                                       int UnseenCount,
                                       InAppNotificationResponse[] Data,
                                       bool HasMore,
                                       string? OlderCursor);

public sealed record InboxSummary(int UnreadCount,
                                  int UnseenCount,
                                  Dictionary<NotificationCategory, int> UnreadByCategory,
                                  DateTime? LatestCreatedAt);

public sealed record InboxItemRequest
{
    public Guid Id { get; init; }
}

public sealed record ArchiveInboxItemRequest
{
    public Guid Id { get; init; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; init; } = string.Empty;
}

public sealed record InboxBulkRequest(DateTimeOffset? UpTo,
                                      NotificationCategory? Category,
                                      string? EntityType,
                                      Guid? EntityId);

public sealed record InboxSeenRequest(DateTimeOffset? UpTo);

public sealed record InboxArchiveReadRequest(DateTimeOffset? UpTo, NotificationCategory? Category);

public sealed record InboxBulkResponse(int UpdatedCount, int UnreadCount, int UnseenCount);

public sealed record InboxArchiveReadResponse(int ArchivedCount, int UnreadCount, int UnseenCount);

public sealed record InboxReadItem(Guid Id, bool IsRead);

[BatchLimits(500)]
public sealed record InboxBatchReadRequest(List<InboxReadItem?>? Items);