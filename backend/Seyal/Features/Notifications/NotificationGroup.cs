namespace Seyal.Features.Notifications;

public sealed class NotificationGroup : Group
{
    public NotificationGroup()
    {
        Configure("notifications", ep => { ep.Description(x => x.WithTags("Notifications & Templating")); });
    }
}