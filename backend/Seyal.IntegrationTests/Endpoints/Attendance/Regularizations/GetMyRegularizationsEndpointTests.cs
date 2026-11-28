using FastEndpoints;
using Gridify;
using Seyal.Features.Attendance.Regularizations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Regularizations;

public class GetMyRegularizationsEndpointTests(SeyalAppFixture app) : RegularizationTestBase(app)
{
    [Fact]
    public async Task PersonalListFiltersBeforeCountAndSupportsGridify()
    {
        var request = await SubmitAsync();
        var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"));
        var (_, body) =
            await client
                .GETAsync<GetMyRegularizationsEndpoint, RegularizationListQuery, Paging<RegularizationResponse>>(
                    new() { Filter = $"Id={request.Id}", PageSize = 10 });
        body.Count.ShouldBe(1);
        body.Data.Single().Id.ShouldBe(request.Id);
        var stranger = await CreateApproverClientAsync();
        var (_, other) =
            await stranger
                .GETAsync<GetMyRegularizationsEndpoint, RegularizationListQuery, Paging<RegularizationResponse>>(new());
        other.Count.ShouldBe(0);
        other.Data.Count().ShouldBe(0);
    }
}