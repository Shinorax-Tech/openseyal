namespace Seyal.Domain.Entities.Notifications;

public class ChannelPreferences
{
    public bool Email { get; set; } = true;
    public bool PushApi { get; set; } = true;
    public bool Sms { get; set; } = true;
    public bool InApp { get; set; } = true;
    public bool WhatsApp { get; set; } = true;
}

public class NotificationPreferences
{
    // Key: string representation of NotificationEventType
    // Value: Channel preferences for that event
    public Dictionary<string, ChannelPreferences> Preferences { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}