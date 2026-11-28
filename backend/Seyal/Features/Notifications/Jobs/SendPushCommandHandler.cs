using System.Net;
using System.Text.Json;
using Seyal.Data;
using WebPush;
using PushSubscription = Seyal.Domain.Entities.Notifications.PushSubscription;

namespace Seyal.Features.Notifications.Jobs;

public class SendPushCommandHandler(IServiceScopeFactory scopeFactory, IConfiguration config)
    : ICommandHandler<SendPushCommand>
{
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task ExecuteAsync(SendPushCommand command, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (command.OrganizationId.HasValue)
            dbContext.CurrentOrganizationId = command.OrganizationId.Value;
        var subscriptions = await dbContext.PushSubscriptions
                                           .Where(s => s.EmployeeId == command.EmployeeId)
                                           .ToListAsync(ct);

        if (subscriptions.Count == 0)
            return;

        var subject = config["WebPush:Subject"];
        var publicKey = config["WebPush:PublicKey"];
        var privateKey = config["WebPush:PrivateKey"];

        if (string.IsNullOrEmpty(subject) || string.IsNullOrEmpty(publicKey) || string.IsNullOrEmpty(privateKey))

            // Server missing configuration, cannot send push
            return;

        var vapidDetails = new VapidDetails(subject, publicKey, privateKey);
        var webPushClient = scope.ServiceProvider.GetRequiredService<WebPushClient>();

        // Standardized Web Push JSON Payload Structure
        var payload = JsonSerializer.Serialize(
            new
            {
                title = command.Subject,
                body = command.Body,
                url = command.TargetUrl
            },
            _jsonOptions);

        var staleSubscriptions = new List<PushSubscription>();

        foreach (var sub in subscriptions)
        {
            try
            {
                var pushSub = new WebPush.PushSubscription(sub.Endpoint, sub.P256dh, sub.Auth);
                await webPushClient.SendNotificationAsync(pushSub, payload, vapidDetails, ct);
            }
            catch (WebPushException ex) when (ex.StatusCode is HttpStatusCode.Gone or HttpStatusCode.NotFound)
            {
                // 410 Gone or 404 Not Found means the user revoked permission or the browser un-registered the device.
                // We must delete this from the DB so we don't keep trying to send to it.
                staleSubscriptions.Add(sub);
            }
            catch (Exception)
            {
                // 429 Too Many Requests, or 500 Server Error from Google/Apple.
                // We ignore so it doesn't crash the job for other valid devices the user might have.
                // Depending on strictness, we could throw here to force a FastEndpoints Job Retry.
            }
        }

        if (staleSubscriptions.Count != 0)
        {
            dbContext.PushSubscriptions.RemoveRange(staleSubscriptions);
            await dbContext.SaveChangesAsync(ct);
        }
    }
}