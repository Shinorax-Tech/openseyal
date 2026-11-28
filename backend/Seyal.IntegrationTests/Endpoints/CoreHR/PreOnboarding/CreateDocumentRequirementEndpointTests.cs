using System.Net;
using System.Text.Json;
using Seyal.Domain.Constants;
using Seyal.Features.CoreHR.PreOnboarding;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.PreOnboarding;

public class CreateDocumentRequirementEndpointTests(SeyalAppFixture app) : PreOnboardingTestBase(app)
{
    [Theory, InlineData(0), InlineData(21)]
    public async Task InvalidSize_IsRejected(int size)
    {
        using var client = CreateIdempotentClient();
        (await client.PostAsJsonAsync(
             "/api/v1/onboarding/document-requirements",
             new RequirementInput { Name = "ID", MaxFileSizeMb = size },
             Json)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task BranchManager_CanConfigureOwnBranch_ButNotOrganizationDefaults()
    {
        using var client = CreateIdempotentClient();
        client.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.EmployeesManage);
        client.DefaultRequestHeaders.Add(
            "X-Test-PermissionScopes",
            JsonSerializer.Serialize(
                new[] { new PermissionScopeClaim(AppPermissions.EmployeesManage, false, [DefaultBranchId]) }));
        var response = await client.PostAsJsonAsync(
                           "/api/v1/onboarding/document-requirements",
                           new RequirementInput { BranchId = DefaultBranchId, Name = "ID" },
                           Json);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Remove("Idempotency-Key");
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        (await client.PostAsJsonAsync(
             "/api/v1/onboarding/document-requirements",
             new RequirementInput { Name = "Global ID" },
             Json)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}