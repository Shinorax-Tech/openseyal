using System.Net;
using FastEndpoints;
using Seyal.Features.Approvals;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Approvals;

public class CreateApprovalConfigurationTests(SeyalAppFixture app) : ApprovalConfigurationTestBase(app)
{
    [Fact]
    public async Task CreatedRule_ReturnsCurrentCapabilities()
    {
        var client = ScopedClient([DefaultBranchId], mutation: true);
        var (rsp, response) =
            await client
                .POSTAsync<CreateApprovalConfigurationEndpoint, ApprovalConfigurationInput,
                    ApprovalConfigurationResponse>(new() { BranchId = DefaultBranchId });
        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.CanEdit.ShouldBeTrue();
        response.CanDelete.ShouldBeTrue();
        response.EditDenialReason.ShouldBeNull();
        response.DeleteDenialReason.ShouldBeNull();
    }
}