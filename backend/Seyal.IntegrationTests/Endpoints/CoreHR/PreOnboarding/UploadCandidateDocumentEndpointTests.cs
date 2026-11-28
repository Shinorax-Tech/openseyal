using System.Net;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.PreOnboarding;

public class UploadCandidateDocumentEndpointTests(SeyalAppFixture app) : PreOnboardingTestBase(app)
{
    [Fact]
    public async Task MimeSpoofAndForeignRequirement_AreRejected()
    {
        var requirement = await RequirementAsync();
        var (c, token) = await OpenAsync();
        await UploadAsync(c, token, requirement, "not a PDF"u8.ToArray(), HttpStatusCode.BadRequest);
        await UploadAsync(c, token, Guid.NewGuid(), expected: HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task MandatoryMissing_BlocksSubmit_BranchCustomListReplacesDefaults()
    {
        var organization = await RequirementAsync();
        var branch = await RequirementAsync(branch: DefaultBranchId);
        var (c, token) = await OpenAsync();
        c = await DetailsAsync(c, token);
        c.Requirements.Single().Requirement.Id.ShouldBe(branch);
        using var client = CreateIdempotentClient(c.ConcurrencyToken);
        client.DefaultRequestHeaders.Add("X-Candidate-Token", token);
        (await client.PostAsJsonAsync("/api/v1/onboarding/portal/submit", new { })).StatusCode.ShouldBe(
            HttpStatusCode.BadRequest);
        await UploadAsync(c, token, organization, expected: HttpStatusCode.BadRequest);
    }
}