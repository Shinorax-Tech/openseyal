using System.Net;
using FastEndpoints;
using Seyal.Features.CoreHR.Resignations.Policies;
using Seyal.IntegrationTests.Setup;
using Shouldly;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Resignations.Policies;

public abstract class ResignationPolicyTestBase(SeyalAppFixture app) : ResignationTestBase(app)
{
    protected async Task<ResignationPolicyResponse> CreatePolicyAsync(Guid? branch, int days)
    {
        var (http, result) = await CreateIdempotentClient()
                                 .POSTAsync<CreateResignationPolicyEndpoint, CreateResignationPolicyRequest,
                                     ResignationPolicyResponse>(new() { BranchId = branch, RequiredNoticeDays = days });
        http.StatusCode.ShouldBe(HttpStatusCode.Created);

        return result;
    }
}