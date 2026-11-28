using System.Globalization;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Channels;
using Seyal.Data;
using Seyal.Features.Notifications.Services;
using Seyal.Infrastructure.Authentication;
using StackExchange.Redis;

namespace Seyal.Features.Notifications.Inbox;

public sealed class StreamInboxEndpoint(IServiceScopeFactory scopes,
                                        TimeProvider clock,
                                        ICurrentUserService user,
                                        IConnectionMultiplexer redis,
                                        ILogger<StreamInboxEndpoint> logger) : EndpointWithoutRequest
{
    private static readonly TimeSpan _heartbeatInterval = TimeSpan.FromSeconds(25);
    private static readonly TimeSpan _resumeOverlap = TimeSpan.FromSeconds(5);

    public override void Configure()
    {
        Get("stream");
        Group<InboxGroup>();
        Description(d => d.Produces(StatusCodes.Status200OK, contentType: "text/event-stream"));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        HttpContext.Response.Headers.CacheControl = "no-store";
        await TypedResults.ServerSentEvents(StreamAsync(ct)).ExecuteAsync(HttpContext);
    }

    private async IAsyncEnumerable<SseItem<object>> StreamAsync([EnumeratorCancellation] CancellationToken ct)
    {
        var pending = Channel.CreateBounded<InboxRealtime.Signal>(
            new BoundedChannelOptions(128)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true
            });
        var organizationId = user.OrganizationId!.Value;
        var employeeId = user.EmployeeId!.Value;
        var channel = InboxRealtime.Channel(organizationId, employeeId);
        var subscriber = redis.GetSubscriber();

        void Receive(RedisChannel _, RedisValue message)
        {
            try
            {
                if (JsonSerializer.Deserialize<InboxRealtime.Signal>(message.ToString()) is { } signal &&
                    signal.Event is "notification.created" or "notification.updated" or "inbox.synced")
                    pending.Writer.TryWrite(signal);
            }
            catch (JsonException ex)
            {
                logger.LogWarning(ex, "Invalid inbox Redis message");
            }
        }

        async Task<bool> SubscribeAsync(bool retry)
        {
            try
            {
                // A timed-out subscribe may have already registered the local callback.
                if (retry)
                    await subscriber.UnsubscribeAsync(channel, Receive);
                await subscriber.SubscribeAsync(channel, Receive);

                return true;
            }
            catch (RedisException ex)
            {
                logger.LogWarning(ex, "Inbox Redis subscription failed and will be retried");

                return false;
            }
        }

        try
        {
            var subscribed = await SubscribeAsync(false);
            var needsSnapshot = !subscribed;
            var resumeToken = HttpContext.Request.Headers["Last-Event-ID"].FirstOrDefault() ??
                              HttpContext.Request.Query["since"].FirstOrDefault();
            var since = ParseResumeTime(resumeToken);
            var cursor = Cursor();
            var initial = await ReadSnapshotAsync(organizationId, employeeId, since, ct);

            yield return new(
                new { initial.UnreadCount, initial.UnseenCount, Resuming = resumeToken != null },
                "snapshot") { EventId = cursor };

            if (initial.RecentIds != null)
                yield return new(new { NotificationIds = initial.RecentIds }, "inbox.synced") { EventId = cursor };

            using var heartbeat = new PeriodicTimer(_heartbeatInterval, clock);
            var tick = heartbeat.WaitForNextTickAsync(ct).AsTask();
            var available = pending.Reader.WaitToReadAsync(ct).AsTask();

            while (!ct.IsCancellationRequested)
            {
                await Task.WhenAny(available, tick);

                if (tick.IsCompleted)
                {
                    if (!await tick)
                        break;

                    if (!subscribed)
                        subscribed = await SubscribeAsync(true);

                    var connected = subscribed && subscriber.IsConnected(channel);

                    if (!connected || needsSnapshot)
                    {
                        cursor = Cursor();
                        var current = await ReadSnapshotAsync(organizationId, employeeId, null, ct);

                        yield return new(new { current.UnreadCount, current.UnseenCount }, "snapshot")
                            { EventId = cursor };
                    }
                    else
                    {
                        // Keep-alives carry no ID and do not advance the reconnect cursor.
                        yield return new(new { }, "ping");
                    }

                    needsSnapshot = !connected;
                    tick = heartbeat.WaitForNextTickAsync(ct).AsTask();
                }

                if (available.IsCompleted)
                {
                    if (!await available)
                        break;

                    while (!tick.IsCompleted && pending.Reader.TryRead(out var signal))
                        yield return new(new { signal.NotificationId }, signal.Event) { EventId = Cursor() };

                    available = pending.Reader.WaitToReadAsync(ct).AsTask();
                }
            }
        }
        finally
        {
            pending.Writer.TryComplete();

            try { await subscriber.UnsubscribeAsync(channel, Receive); }
            catch (RedisException ex) { logger.LogWarning(ex, "Could not unsubscribe inbox stream"); }
        }
    }

    private string Cursor()
        => clock.GetUtcNow().ToString("O", CultureInfo.InvariantCulture);

    private async Task<Snapshot> ReadSnapshotAsync(Guid organizationId,
                                                   Guid employeeId,
                                                   DateTime? since,
                                                   CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CurrentOrganizationId = organizationId;
        var now = clock.GetUtcNow().UtcDateTime;
        var active = InboxService.Visible(db, employeeId, now);
        var counts = await InboxService.ReadCountsAsync(active, ct);

        Guid[]? ids = null;

        if (since is { } from)
        {
            // Include a small overlap for clock skew between the writer and SSE host.
            var cutoff = from.AddTicks(-Math.Min(from.Ticks, _resumeOverlap.Ticks));
            ids = await active.Where(n => n.CreatedAt >= cutoff)
                              .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
                              .Select(n => n.Id).Take(100).ToArrayAsync(ct);
        }

        return new(counts.UnreadCount, counts.UnseenCount, ids);
    }

    private static DateTime? ParseResumeTime(string? value)
    {
        if (Guid.TryParse(value, out var id) &&
            id.Version == 7 &&
            long.TryParse(
                id.ToString("N").AsSpan(0, 12),
                NumberStyles.HexNumber,
                CultureInfo.InvariantCulture,
                out var milliseconds) &&
            milliseconds <= DateTimeOffset.MaxValue.ToUnixTimeMilliseconds())
            return DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).UtcDateTime;

        return DateTimeOffset.TryParse(
                   value,
                   CultureInfo.InvariantCulture,
                   DateTimeStyles.AssumeUniversal,
                   out var time)
                   ? time.UtcDateTime
                   : null;
    }

    private sealed record Snapshot(int UnreadCount, int UnseenCount, Guid[]? RecentIds);
}