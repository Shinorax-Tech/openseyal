using System.Net;
using FastEndpoints;
using Seyal.Features.Agent.Endpoints;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Agent.Endpoints;

public class SendMessageTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task SendMessage_ShouldReturnBadRequest_WhenMessageIsEmpty()
    {
        var client = CreateIdempotentClient("0");

        var req = new SendMessageRequest
        {
            SessionId = Guid.NewGuid(),
            Message = ""
        };

        var (rsp, res) = await client.POSTAsync<SendMessageEndpoint, SendMessageRequest, ProblemDetails>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        res.Errors.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task SendMessage_ShouldReturnBadRequest_WhenMessageIsTooLong()
    {
        var client = CreateIdempotentClient("0");

        var req = new SendMessageRequest
        {
            SessionId = Guid.NewGuid(),
            Message = new('A', 4001) // Max is 4000
        };

        var (rsp, res) = await client.POSTAsync<SendMessageEndpoint, SendMessageRequest, ProblemDetails>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        res.Errors.ShouldNotBeEmpty();
    }
}