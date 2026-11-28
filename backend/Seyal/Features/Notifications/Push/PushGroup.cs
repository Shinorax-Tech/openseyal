namespace Seyal.Features.Notifications.Push;

public sealed class PushGroup : SubGroup<NotificationGroup>
{
    public PushGroup()
    {
        Configure("push", ep => { ep.Description(x => x.WithTags("Push Notifications")); });
    }
}