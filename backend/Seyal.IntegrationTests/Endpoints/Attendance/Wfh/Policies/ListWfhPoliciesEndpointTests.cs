using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Features.Attendance.Wfh;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Wfh;

public class ListWfhPoliciesEndpointTests(SeyalAppFixture app) : WfhTestBase(app)
{
    [Fact]
    public async Task ListsOrganizationPolicy()
    {
        var policy = await SeedPolicyAsync();
        var (response, page) = await CreateClient()
                                   .GETAsync<ListWfhPoliciesEndpoint, WfhPolicyListQuery, Paging<WfhPolicyResponse>>(
                                       new());
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Select(p => p.Id).ShouldBe([policy.Id]);
    }
}