using System.Text.Json;
using Seyal.Data;
using Seyal.Infrastructure.Authentication;
using Svix.Exceptions;

namespace Seyal.Features.Identity.Webhooks;

public class ClerkWebhookEndpoint(DbContextOptions<AppDbContext> dbOptions,
                                  IConfiguration config,
                                  IWebhookVerifier webhookVerifier,
                                  ClerkUserProvisioningService provisioning,
                                  TimeProvider timeProvider,
                                  IUserContextService userContextService,
                                  IPermissionCacheService permissionCache) : EndpointWithoutRequest
{
    public override void Configure()
    {
        Post("webhooks/clerk");
        Group<IdentityGroup>();
        AllowAnonymous();
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var webhookSecret = config["Clerk:WebhookSecret"];

        if (string.IsNullOrEmpty(webhookSecret))
            throw new ApiException(400, "Clerk webhook secret is not configured.");

        using var reader = new StreamReader(HttpContext.Request.Body);
        var content = await reader.ReadToEndAsync(ct);

        try
        {
            webhookVerifier.Verify(content, webhookSecret, HttpContext.Request.Headers);
        }
        catch (WebhookVerificationException)
        {
            await Send.UnauthorizedAsync(ct);

            return;
        }

        var clerkEvent = JsonSerializer.Deserialize<ClerkWebhookEvent>(content);

        if (clerkEvent?.Data == null)
        {
            await Send.OkAsync(cancellation: ct);

            return;
        }

        // The verified webhook selects its organization independently of any HTTP caller identity.
        await using var dbContext = new AppDbContext(dbOptions, timeProvider: timeProvider);

        switch (clerkEvent.Type)
        {
            case "user.created":
            case "user.updated":
                await provisioning.ProvisionAsync(clerkEvent.Data, ct);

                break;

            case "user.deleted":
                await DeleteUserAsync(dbContext, clerkEvent.Data, ct);

                break;
        }

        await Send.OkAsync(cancellation: ct);
    }

    private async Task DeleteUserAsync(AppDbContext dbContext, ClerkWebhookData data, CancellationToken ct)
    {
        var user = await dbContext.Users.FirstOrDefaultAsync(u => u.ClerkId == data.Id, ct);

        if (user != null)
        {
            var organizationId = user.OrganizationId;
            var userId = user.Id;
            dbContext.Users.Remove(user);
            await dbContext.SaveChangesAsync(ct);
            await userContextService.InvalidateUserContextAsync(data.Id, ct);
            await permissionCache.InvalidateUserPermissionsAsync(organizationId, userId, ct);
        }
    }
}