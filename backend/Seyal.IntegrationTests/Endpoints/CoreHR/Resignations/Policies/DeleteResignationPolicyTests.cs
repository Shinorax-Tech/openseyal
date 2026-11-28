using System.Net;
using FastEndpoints;
using Seyal.Features.CoreHR.Resignations.Policies;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Resignations.Policies;

public class DeleteResignationPolicyTests(SeyalAppFixture app) : ResignationPolicyTestBase(app)
{
    [Fact]
    public async Task DeleteResignationPolicy_BranchOverride_RestoresOrganizationDefault()
    {
        await CreatePolicyAsync(null, 60);
        var policy = await CreatePolicyAsync(DefaultBranchId, 90);
        var response = await CreateIdempotentClient(policy.ConcurrencyToken)
                           .DELETEAsync<DeleteResignationPolicyEndpoint, DeleteResignationPolicyRequest>(
                               new() { Id = policy.Id });
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SubmitAsync()).NoticePeriodDaysRequired.ShouldBe(60);
    }
}