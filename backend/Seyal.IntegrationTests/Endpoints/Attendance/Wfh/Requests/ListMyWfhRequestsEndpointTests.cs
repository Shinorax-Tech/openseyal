using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Features.Attendance.Wfh;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Wfh;

public class ListMyWfhRequestsEndpointTests(SeyalAppFixture app) : WfhTestBase(app)
{
    [Fact]
    public async Task ListsOwnRequests()
    {
        var request = await SeedRequestAsync();
        var (response, page) = await CreateClient()
                                   .GETAsync<ListMyWfhRequestsEndpoint, WfhListQuery,
                                       Paging<WfhRequestResponse>>(new());
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Select(r => r.Id).ShouldBe([request.Id]);
    }
}