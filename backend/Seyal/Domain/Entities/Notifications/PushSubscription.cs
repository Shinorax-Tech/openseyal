namespace Seyal.Domain.Entities.Notifications;

public class PushSubscription : BaseEntity
{
    public Guid EmployeeId { get; set; }

    public string Endpoint { get; set; } = string.Empty; // The URL to Google/Apple/Mozilla push server
    public string P256dh { get; set; } = string.Empty;   // Public key of the client device
    public string Auth { get; set; } = string.Empty;     // Auth secret of the client device

    public string? DeviceName { get; set; } // e.g., "Chrome on Windows"

    public Organization Organization { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
    public Guid OrganizationId { get; set; }
}