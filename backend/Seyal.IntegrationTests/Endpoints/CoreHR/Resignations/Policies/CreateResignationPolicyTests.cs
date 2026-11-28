using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Resignations.Policies;

public class CreateResignationPolicyTests(SeyalAppFixture app) : ResignationPolicyTestBase(app)
{
    [Fact]
    public async Task CreateResignationPolicy_OrganizationAndBranchScopes_CreatesSeparatePolicies()
    {
        var organizationPolicy = await CreatePolicyAsync(null, 60);
        var branchPolicy = await CreatePolicyAsync(DefaultBranchId, 90);

        organizationPolicy.BranchId.ShouldBeNull();
        organizationPolicy.RequiredNoticeDays.ShouldBe(60);
        branchPolicy.BranchId.ShouldBe(DefaultBranchId);
        branchPolicy.RequiredNoticeDays.ShouldBe(90);
    }
}