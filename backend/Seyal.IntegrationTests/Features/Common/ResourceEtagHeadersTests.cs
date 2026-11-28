using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Moq;
using Seyal.Features.Common;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Features.Common;

public class ResourceEtagHeadersTests
{
    [Theory, InlineData("123", "\"123\""), InlineData("\"123\"", "\"123\""), InlineData(null, null),
     InlineData("", null), InlineData(" ", null)]
    public void Resource_UsesTheTopLevelTokenWithoutDoubleQuoting(string? token, string? expected)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        ResourceEtagHeaders.Apply(context.Response, new { ConcurrencyToken = token });
        context.Response.Headers.ETag.ToString().ShouldBe(expected ?? "");
    }

    [Theory, InlineData("GET", 200), InlineData("POST", 200), InlineData("POST", 201),
     InlineData("PUT", 200), InlineData("PUT", 201), InlineData("PATCH", 200), InlineData("DELETE", 200)]
    public void SuccessfulResources_ReceiveEtagRegardlessOfMethod(string method, int status)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Response.StatusCode = status;
        ResourceEtagHeaders.Apply(context.Response, new { ConcurrencyToken = "123" });
        context.Response.Headers.ETag.ToString().ShouldBe("\"123\"");
    }

    [Theory, InlineData("GET", 200), InlineData("PATCH", 200), InlineData("POST", 201)]
    public void Resource_PreservesAnExplicitResourceEtag(string method, int status)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Response.StatusCode = status;
        context.Response.Headers.ETag = "\"explicit\"";
        ResourceEtagHeaders.Apply(context.Response, new { ConcurrencyToken = "123" });
        context.Response.Headers.ETag.ToString().ShouldBe("\"explicit\"");
    }

    [Theory, InlineData("GET", 404), InlineData("GET", 403), InlineData("GET", 500), InlineData("PATCH", 412),
     InlineData("POST", 400), InlineData("POST", 202), InlineData("POST", 207), InlineData("DELETE", 204)]
    public void OtherStatuses_DoNotAcquireAnEtag(string method, int status)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Response.StatusCode = status;
        ResourceEtagHeaders.Apply(context.Response, new { ConcurrencyToken = "123" });
        context.Response.Headers.ContainsKey("ETag").ShouldBeFalse();
    }

    [Theory, InlineData(200), InlineData(201)]
    public void StartedResponse_DoesNotAcquireAnEtag(int status)
    {
        var feature = new Mock<IHttpResponseFeature>();
        var headers = new HeaderDictionary();
        feature.SetupGet(x => x.StatusCode).Returns(status);
        feature.SetupGet(x => x.HasStarted).Returns(true);
        feature.SetupGet(x => x.Headers).Returns(headers);
        var context = new DefaultHttpContext();
        context.Features.Set(feature.Object);

        ResourceEtagHeaders.Apply(context.Response, new { ConcurrencyToken = "123" });

        headers.ContainsKey("ETag").ShouldBeFalse();
    }

    [Theory, InlineData("GET", 200), InlineData("PATCH", 200), InlineData("POST", 201)]
    public void Resource_DoesNotUseNestedTokensForCollectionsOrUnversionedResponses(string method, int status)
    {
        object?[] responses =
        [
            null,
            new { Data = new[] { new { ConcurrencyToken = "123" } } },
            new[] { new { ConcurrencyToken = "123" } },
            new { Name = "Unversioned" },
            new { ConcurrencyToken = 123 },
            new { ConcurrencyToken = " " }
        ];

        foreach (var response in responses)
        {
            var context = new DefaultHttpContext();
            context.Request.Method = method;
            context.Response.StatusCode = status;
            ResourceEtagHeaders.Apply(context.Response, response);
            context.Response.Headers.ContainsKey("ETag").ShouldBeFalse();
        }
    }
}