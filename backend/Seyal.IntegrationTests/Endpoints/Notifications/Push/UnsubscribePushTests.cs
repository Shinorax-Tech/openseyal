using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Features.Notifications.Push;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Notifications.Push;

public class UnsubscribePushTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UnsubscribePush_ExistingSubscription_RemovesSubscription()
    {
        var endpointUrl = "https://fcm.googleapis.com/fcm/send/fake-endpoint-3";

        await ExecuteDbContextAsync(async db =>
        {
            db.PushSubscriptions.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    Endpoint = endpointUrl,
                    P256dh = "p256dh",
                    Auth = "auth",
                    DeviceName = "Device"
                });
            await db.SaveChangesAsync();
        });

        var request = new UnsubscribePushRequest
        {
            Endpoint = endpointUrl
        };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.POSTAsync<UnsubscribePushEndpoint, UnsubscribePushRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var exists = await ExecuteDbContextAsync(async db =>
                         await db.PushSubscriptions.AsNoTracking().AnyAsync(s => s.Endpoint == request.Endpoint));

        exists.ShouldBeFalse();
    }

    [Fact]
    public async Task UnsubscribePush_NonExistentOrDifferentUserSubscription_SucceedsWithoutError()
    {
        // Even if it doesn't exist, it should return OK (idempotent delete)
        var request = new UnsubscribePushRequest
        {
            Endpoint = "https://fcm.googleapis.com/fcm/send/non-existent"
        };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.POSTAsync<UnsubscribePushEndpoint, UnsubscribePushRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}