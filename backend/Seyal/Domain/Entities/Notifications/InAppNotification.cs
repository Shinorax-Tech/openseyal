using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Notifications;

public sealed class InAppNotification : BaseEntity
{
    public Guid EmployeeId { get; set; }
    public Guid? BranchId { get; set; }
    public NotificationEventType EventType { get; set; }
    public NotificationCategory Category { get; set; }
    public NotificationPriority Priority { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string? ActionUrl { get; set; }
    public string? EntityType { get; set; }
    public Guid? EntityId { get; set; }
    public Guid? ActorEmployeeId { get; set; }
    public string? MetadataJson { get; set; }
    public string? DeduplicationKey { get; set; }
    public DateTime? SeenAt { get; set; }
    public DateTime? ReadAt { get; set; }
    public DateTime? ArchivedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public Guid OrganizationId { get; set; }
}