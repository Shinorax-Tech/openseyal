using System.Net;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Features.CoreHR.PreOnboarding;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.PreOnboarding;

public class GetCandidatePortalEndpointTests(SeyalAppFixture app) : PreOnboardingTestBase(app)
{
    [Fact]
    public async Task QueryToken_WithoutClerkClaims_ReturnsOwnDataAndPreservesXmin()
    {
        var (c, token) = await OpenAsync();
        using var client = CreateClient(x =>
        {
            x.DefaultRequestHeaders.Add("X-Test-UserId", "none");
            x.DefaultRequestHeaders.Add("X-Test-OrganizationId", "none");
            x.DefaultRequestHeaders.Add("X-Test-EmployeeId", "none");
            x.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        });
        var response = await client.GetAsync("/api/v1/onboarding/portal?token=" + token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var data = (await response.Content.ReadFromJsonAsync<CandidateDetailResponse>(Json))!;
        data.Id.ShouldBe(c.Id);
        data.LastAccessedAt.ShouldNotBeNull();
        data.ConcurrencyToken.ShouldBe(c.ConcurrencyToken);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        data.RoleAssignments.ShouldBeEmpty();
        data.Dispatches.ShouldBeEmpty();
        (await GetAsync(c.Id)).ConcurrencyToken.ShouldBe(c.ConcurrencyToken);
    }

    [Theory, InlineData("missing"), InlineData("malformed"), InlineData("expired"), InlineData("wrong-organization")]
    public async Task InvalidTokens_AreUnauthorized(string kind)
    {
        var (c, token) = await OpenAsync();

        if (kind == "expired")
        {
            await ExecuteDbContextAsync(async db =>
            {
                var row = await db.CandidateOnboardings.SingleAsync(x => x.Id == c.Id);
                row.TokenExpiresAt = DateTime.UtcNow.AddDays(-1);
                await db.SaveChangesAsync();
            });
        }
        if (kind == "wrong-organization")
            token = Guid.NewGuid().ToString("N") + token[32..];
        if (kind == "malformed")
            token = "invalid";
        using var client = CreateClient();
        if (kind != "missing")
            client.DefaultRequestHeaders.Add("X-Candidate-Token", token);
        (await client.GetAsync("/api/v1/onboarding/portal")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task OfferSent_IsReadOnly_AndRevocationInvalidatesLink()
    {
        var (c, token) = await OpenAsync(false);
        using var client = CreateIdempotentClient(c.ConcurrencyToken);
        client.DefaultRequestHeaders.Add("X-Candidate-Token", token);
        var response = await client.PostAsJsonAsync(
                           "/api/v1/onboarding/portal/details",
                           new { Details = CompleteDetails() },
                           Json);
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        c = await ActionAsync(c, "revoke-offer", new { Reason = "Position closed" });
        c.Status.ShouldBe(CandidateStatus.OfferRevoked);
        (await client.GetAsync("/api/v1/onboarding/portal")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task UnknownDocumentAndActorWithoutManagementPermission_CannotRead()
    {
        var (c, token) = await OpenAsync();
        using var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Candidate-Token", token);
        (await client.GetAsync($"/api/v1/onboarding/portal/documents/{Guid.NewGuid()}/download-url")).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
        using var readOnly = CreateClient(x => x.DefaultRequestHeaders.Add(
            "X-Test-Permissions",
            AppPermissions.EmployeesRead));
        (await readOnly.GetAsync($"/api/v1/onboarding/candidates/{c.Id}")).StatusCode
                                                                          .ShouldBe(HttpStatusCode.Forbidden);
    }
}