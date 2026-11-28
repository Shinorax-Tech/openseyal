using Quartz;
using Seyal.Data;

namespace Seyal.Features.Notifications.Inbox;

[DisallowConcurrentExecution]
public sealed class InAppNotificationRetentionJob(IServiceScopeFactory scopes, TimeProvider clock) : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = clock.GetUtcNow().UtcDateTime;
        var archived = now.AddDays(-30);
        var read = now.AddDays(-90);
        var expired = now.AddDays(-7);
        var unread = now.AddDays(-180);

        // Retention is a system job across all organizations.
        var rows = db.InAppNotifications.IgnoreQueryFilters();
        var old = rows.Where(n => n.ExpiresAt <= expired ||
                                  (n.ArchivedAt != null && n.ArchivedAt <= archived) ||
                                  (n.ArchivedAt == null && n.ReadAt != null && n.ReadAt <= read) ||
                                  (n.ArchivedAt == null && n.ReadAt == null && n.CreatedAt <= unread));
        int deleted;

        do
        {
            var ids = old.OrderBy(n => n.CreatedAt).ThenBy(n => n.Id).Select(n => n.Id).Take(1000);
            deleted = await rows.Where(n => ids.Contains(n.Id)).ExecuteDeleteAsync(cancellationToken);
        } while (deleted > 0);
    }
}