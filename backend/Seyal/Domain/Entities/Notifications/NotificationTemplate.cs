using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Notifications;

public class NotificationTemplate : BaseEntity, ICanSoftDelete, IOrgScoped
{
    public NotificationEventType EventType { get; set; }
    public NotificationChannel Channel { get; set; }

    public string SubjectTemplate { get; set; } = string.Empty;
    public string BodyTemplate { get; set; } = string.Empty;

    public Organization Organization { get; set; } = null!;
    public Branch? Branch { get; set; }
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? BranchId { get; set; }
}