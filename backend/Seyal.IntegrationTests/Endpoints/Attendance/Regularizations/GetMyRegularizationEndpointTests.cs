using System.Net;
using FastEndpoints;
using Seyal.Features.Attendance.Regularizations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Regularizations;

public class GetMyRegularizationEndpointTests(SeyalAppFixture app) : RegularizationTestBase(app)
{
    [Fact]
    public async Task PersonalDetailSetsEtagAndHidesOtherEmployees()
    {
        var request = await SubmitAsync();
        var (http, body) = await CreateClient()
                               .GETAsync<GetMyRegularizationEndpoint, RegularizationIdRequest, RegularizationResponse>(
                                   new() { Id = request.Id });
        http.StatusCode.ShouldBe(HttpStatusCode.OK);
        http.Headers.ETag.ShouldNotBeNull();
        body.Id.ShouldBe(request.Id);
        var (hidden, _) =
            await (await CreateApproverClientAsync())
                .GETAsync<GetMyRegularizationEndpoint, RegularizationIdRequest, EmptyResponse>(
                    new() { Id = request.Id });
        hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}