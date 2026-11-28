using System.Net;
using Gridify;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Features.CoreHR.PreOnboarding;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.PreOnboarding;

public class ListCandidateEndpointTests(SeyalAppFixture app) : PreOnboardingTestBase(app)
{
    [Fact]
    public async Task GridifyFiltersUseCurrentReadiness_WhenRequirementsChange()
    {
        var (c, token) = await OpenAsync();
        c = await DetailsAsync(c, token);
        c = await PostAsync<CandidateDetailResponse>("portal/submit", new { }, c.ConcurrencyToken, token);
        await RequirementAsync();
        using var client = CreateClient();
        var response = await client.GetAsync(
                           "/api/v1/onboarding/candidates?filter=Status=UnderReview&orderBy=FirstName&page=1&pageSize=10");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var result = (await response.Content.ReadFromJsonAsync<Paging<CandidateSummaryResponse>>(Json))!;
        result.Count.ShouldBe(1);
        result.Data.Single().Id.ShouldBe(c.Id);
        result.Data.Single().Status.ShouldBe(CandidateStatus.UnderReview);
    }
}