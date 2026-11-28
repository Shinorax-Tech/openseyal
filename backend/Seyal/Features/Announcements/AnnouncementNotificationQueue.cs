using Seyal.Features.Notifications.Jobs;

namespace Seyal.Features.Announcements;

public interface IAnnouncementNotificationQueue
{
    Task EmailAsync(SendEmailCommand command);
    Task PushAsync(SendPushCommand command);
}

public sealed class AnnouncementNotificationQueue : IAnnouncementNotificationQueue
{
    public async Task EmailAsync(SendEmailCommand command)
        => await command.QueueJobAsync();

    public async Task PushAsync(SendPushCommand command)
        => await command.QueueJobAsync();
}