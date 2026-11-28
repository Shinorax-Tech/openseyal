using System.Net;
using Seyal.Features.CoreHR.PreOnboarding;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.PreOnboarding;

public class RefreshCandidatePortalLinkEndpointTests(SeyalAppFixture app) : PreOnboardingTestBase(app)
{
    [Theory, InlineData(0), InlineData(31)]
    public async Task InvalidValidity_IsRejected(int days)
    {
        var (c, _) = await OpenAsync();
        using var client = CreateIdempotentClient(c.ConcurrencyToken);
        (await client.PostAsJsonAsync(
             $"/api/v1/onboarding/candidates/{c.Id}/portal-link/refresh",
             new { ValidityDays = days })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ExtensionPreservesToken_RefreshInvalidatesItBeforeReplay()
    {
        var (c, token) = await OpenAsync();
        c = await ActionAsync(c, "portal-link/extend", new { ValidityDays = 30 });
        using var portal = CreateIdempotentClient(c.ConcurrencyToken);
        portal.DefaultRequestHeaders.Add("X-Candidate-Token", token);
        var sent = await portal.PostAsJsonAsync(
                       "/api/v1/onboarding/portal/details",
                       new { Details = CompleteDetails() },
                       Json);
        sent.StatusCode.ShouldBe(HttpStatusCode.OK);
        c = await GetAsync(c.Id);
        var refreshed = await PostAsync<PortalLinkResponse>(
                            $"candidates/{c.Id}/portal-link/refresh",
                            new { SendEmail = false },
                            c.ConcurrencyToken);
        (await portal.PostAsJsonAsync("/api/v1/onboarding/portal/details", new { Details = CompleteDetails() }, Json))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        refreshed.ConcurrencyToken.ShouldNotBe(c.ConcurrencyToken);
    }

    [Fact]
    public async Task StaleCandidateVersion_ReturnsPreconditionFailed()
    {
        var (c, _) = await OpenAsync();
        var stale = c.ConcurrencyToken;
        c = await ActionAsync(c, "portal-link/extend");
        using var client = CreateIdempotentClient(stale);
        (await client.PostAsJsonAsync($"/api/v1/onboarding/candidates/{c.Id}/portal-link/refresh", new { })).StatusCode
            .ShouldBe(HttpStatusCode.PreconditionFailed);
    }
}