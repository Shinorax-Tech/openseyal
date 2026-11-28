using System.Net;
using FastEndpoints;
using Seyal.Features.CoreHR.Resignations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Resignations;

public class GetMyResignationTests(SeyalAppFixture app) : ResignationTestBase(app)
{
    [Fact]
    public async Task GetMyResignation_OtherEmployee_ReturnsNotFound()
    {
        var request = await SubmitAsync();
        var client = await CreateApproverClientAsync();
        var (detail, _) =
            await client.GETAsync<GetMyResignationEndpoint, ResignationIdRequest, EmptyResponse>(
                new() { Id = request.Id });
        detail.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}