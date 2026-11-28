using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Features.CoreHR.Resignations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Resignations;

public class GetMyResignationsTests(SeyalAppFixture app) : ResignationTestBase(app)
{
    [Fact]
    public async Task GetMyResignations_OtherEmployee_ReturnsEmptyHistory()
    {
        await SubmitAsync();
        var client = await CreateApproverClientAsync();
        var (own, page) =
            await client.GETAsync<GetMyResignationsEndpoint, GetMyResignationsRequest, Paging<ResignationResponse>>(
                new());
        own.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Count.ShouldBe(0);
    }
}