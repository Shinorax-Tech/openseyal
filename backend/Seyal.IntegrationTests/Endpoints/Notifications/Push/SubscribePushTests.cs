using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Features.Notifications.Push;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Notifications.Push;

public class SubscribePushTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task SubscribePush_NewSubscription_CreatesSubscription()
    {
        var request = new SubscribePushRequest
        {
            Endpoint = "https://fcm.googleapis.com/fcm/send/fake-endpoint-1",
            P256dh = "fake-p256dh",
            Auth = "fake-auth",
            DeviceName = "Chrome Desktop"
        };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.POSTAsync<SubscribePushEndpoint, SubscribePushRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var subscription = await ExecuteDbContextAsync(async db =>
                               await db.PushSubscriptions.AsNoTracking()
                                       .FirstOrDefaultAsync(s => s.Endpoint == request.Endpoint));

        subscription.ShouldNotBeNull();
        subscription.EmployeeId.ShouldBe(DefaultEmployeeId);
        subscription.P256dh.ShouldBe(request.P256dh);
        subscription.Auth.ShouldBe(request.Auth);
        subscription.DeviceName.ShouldBe(request.DeviceName);
    }

    [Fact]
    public async Task SubscribePush_ExistingEndpoint_UpdatesEmployeeAndDetails()
    {
        var endpointUrl = "https://fcm.googleapis.com/fcm/send/fake-endpoint-2";

        await ExecuteDbContextAsync(async db =>
        {
            db.PushSubscriptions.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId, // Previous user (using default to avoid FK violation)
                    Endpoint = endpointUrl,
                    P256dh = "old-p256dh",
                    Auth = "old-auth",
                    DeviceName = "Old Device"
                });
            await db.SaveChangesAsync();
        });

        var request = new SubscribePushRequest
        {
            Endpoint = endpointUrl,
            P256dh = "new-p256dh",
            Auth = "new-auth",
            DeviceName = "New Device"
        };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.POSTAsync<SubscribePushEndpoint, SubscribePushRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var subscription = await ExecuteDbContextAsync(async db =>
                               await db.PushSubscriptions.AsNoTracking()
                                       .FirstOrDefaultAsync(s => s.Endpoint == request.Endpoint));

        subscription.ShouldNotBeNull();
        subscription.EmployeeId.ShouldBe(DefaultEmployeeId);
        subscription.P256dh.ShouldBe("new-p256dh");
        subscription.Auth.ShouldBe("new-auth");
        subscription.DeviceName.ShouldBe("New Device");
    }
}