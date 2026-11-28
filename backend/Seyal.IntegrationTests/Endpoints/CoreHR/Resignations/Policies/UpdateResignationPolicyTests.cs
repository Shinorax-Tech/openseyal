using System.Net;
using FastEndpoints;
using Seyal.Features.CoreHR.Resignations.Policies;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Resignations.Policies;

public class UpdateResignationPolicyTests(SeyalAppFixture app) : ResignationPolicyTestBase(app)
{
    [Fact]
    public async Task UpdateResignationPolicy_StaleToken_ReturnsPreconditionFailed()
    {
        var policy = await CreatePolicyAsync(DefaultBranchId, 90);
        var (stale, _) = await CreateIdempotentClient("1")
                             .PATCHAsync<UpdateResignationPolicyEndpoint, UpdateResignationPolicyRequest,
                                 EmptyResponse>(
                                 new() { Id = policy.Id, BranchId = DefaultBranchId, RequiredNoticeDays = 45 });
        stale.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }
}