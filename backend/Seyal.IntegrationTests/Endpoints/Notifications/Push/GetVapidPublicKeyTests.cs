using System.Net;
using FastEndpoints;
using Seyal.Features.Notifications.Push;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Notifications.Push;

public class GetVapidPublicKeyTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetVapidPublicKey_ReturnsSuccessAndKey()
    {
        var client = CreateClient();

        var (rsp, res) = await client.GETAsync<GetVapidPublicKeyEndpoint, VapidPublicKeyResponse>();

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.PublicKey.ShouldNotBeNullOrEmpty();
    }
}