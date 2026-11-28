using System.Net;
using Microsoft.EntityFrameworkCore;
using Seyal.Features.CoreHR.PreOnboarding;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.PreOnboarding;

public class UpdateCandidateDetailsEndpointTests(SeyalAppFixture app) : PreOnboardingTestBase(app)
{
    [Fact]
    public async Task ConcurrentDetails_OnlyOneVersionCanCommit()
    {
        var (c, token) = await OpenAsync();
        using var first = CreateIdempotentClient(c.ConcurrencyToken);
        first.DefaultRequestHeaders.Add("X-Candidate-Token", token);
        using var second = CreateIdempotentClient(c.ConcurrencyToken);
        second.DefaultRequestHeaders.Add("X-Candidate-Token", token);
        var responses = await Task.WhenAll(
                            first.PostAsJsonAsync(
                                "/api/v1/onboarding/portal/details",
                                new { Details = CompleteDetails() },
                                Json),
                            second.PostAsJsonAsync(
                                "/api/v1/onboarding/portal/details",
                                new { Details = CompleteDetails() },
                                Json));
        responses.Count(x => x.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        responses.Count(x => x.StatusCode == HttpStatusCode.PreconditionFailed).ShouldBe(1);
    }

    [Fact]
    public async Task SameIdempotencyKeyForDifferentCandidates_DoesNotReplayForeignResponse()
    {
        var (first, firstToken) = await OpenAsync();
        var input = new CandidateInput
        {
            FirstName = "Other", LastName = "Candidate", Email = "second_" + TestExecutionId + "@test.com",
            Phone = first.Phone,
            InitialAssignment = first.InitialAssignment, OfferedAnnualCtc = first.OfferedAnnualCtc,
            ProposedJoiningDate = first.ProposedJoiningDate,
            RoleAssignments = first.RoleAssignments,
            SalaryComponents = await ExecuteDbContextAsync(db
                                   => db.CandidateOnboardings.Where(x => x.Id == first.Id)
                                        .Select(x => x.SalaryComponents).SingleAsync())
        };
        var second = await PostAsync<CandidateDetailResponse>("candidates", input, status: HttpStatusCode.Created);
        second = await ActionAsync(second, "send-offer");
        second = await ActionAsync(second, "accept-offer");
        var link = await PostAsync<PortalLinkResponse>(
                       $"candidates/{second.Id}/portal-link/refresh",
                       new { SendEmail = false },
                       second.ConcurrencyToken);
        var secondToken = Uri.UnescapeDataString(new Uri(link.Url).Query[7..]);
        second = await GetAsync(second.Id);
        var key = Guid.NewGuid().ToString();

        foreach (var (candidate, token) in new[] { (first, firstToken), (second, secondToken) })
        {
            using var client = CreateIdempotentClient(candidate.ConcurrencyToken);
            client.DefaultRequestHeaders.Remove("Idempotency-Key");
            client.DefaultRequestHeaders.Add("Idempotency-Key", key);
            client.DefaultRequestHeaders.Add("X-Candidate-Token", token);
            var response = await client.PostAsJsonAsync(
                               "/api/v1/onboarding/portal/details",
                               new { Details = CompleteDetails() },
                               Json);
            response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            (await response.Content.ReadFromJsonAsync<CandidateDetailResponse>(Json))!.Id.ShouldBe(candidate.Id);
        }
    }
}