using System.Net;
using System.Text.Json;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Constants;
using Seyal.Features.CoreHR.Invitations;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Invitations;

public class GetOnboardingDesignationsEndpointTests(SeyalAppFixture app) : OnboardingTestBase(app)
{
    [Theory, InlineData("missing-branch", HttpStatusCode.BadRequest),
     InlineData("unknown-branch", HttpStatusCode.NotFound), InlineData("invalid-department", HttpStatusCode.BadRequest),
     InlineData("no-permission", HttpStatusCode.Forbidden), InlineData("outside-scope", HttpStatusCode.Forbidden),
     InlineData("invalid-filter", HttpStatusCode.BadRequest), InlineData("invalid-sort", HttpStatusCode.BadRequest),
     InlineData("invalid-page", HttpStatusCode.BadRequest)]
    public async Task InvalidRequest_ReturnsExpectedStatus(string scenario, HttpStatusCode expected)
    {
        var client = CreateClient();
        var req = new GetOnboardingDesignationsRequest { BranchId = DefaultBranchId };

        switch (scenario)
        {
            case "missing-branch":
                req.BranchId = Guid.Empty;

                break;
            case "unknown-branch":
                req.BranchId = Guid.NewGuid();

                break;
            case "invalid-department":
                req.DepartmentId = Guid.NewGuid();

                break;
            case "no-permission":
                client.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");

                break;
            case "outside-scope":
                client.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.EmployeesManage);
                client.DefaultRequestHeaders.Add(
                    "X-Test-PermissionScopes",
                    JsonSerializer.Serialize(
                        new[]
                        {
                            new PermissionScopeClaim(AppPermissions.EmployeesManage, false, [Guid.NewGuid()])
                        }));

                break;
            case "invalid-filter":
                req.Filter = "Permissions=hidden";

                break;
            case "invalid-sort":
                req.OrderBy = "Permissions";

                break;
            case "invalid-page":
                req.Page = -1;

                break;
        }
        var (response, _) =
            await client.GETAsync<GetOnboardingDesignationsEndpoint, GetOnboardingDesignationsRequest, EmptyResponse>(
                req);
        response.StatusCode.ShouldBe(expected);
    }

    [Fact]
    public async Task SelectedDepartment_ReturnsOnlyItsDesignations_AndMissingDepartmentReturnsEmptyPage()
    {
        var assignment = await RequestAsync();
        var client = CreateClient();
        var (response, page) = await client.GETAsync<GetOnboardingDesignationsEndpoint,
                                   GetOnboardingDesignationsRequest, Paging<OnboardingOption>>(
                                   new()
                                   {
                                       BranchId = DefaultBranchId,
                                       DepartmentId = assignment.InitialAssignment.DepartmentId
                                   });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Select(d => d.Id).ShouldBe([assignment.InitialAssignment.DesignationId]);
        var (_, empty) = await client.GETAsync<GetOnboardingDesignationsEndpoint,
                             GetOnboardingDesignationsRequest, Paging<OnboardingOption>>(
                             new() { BranchId = DefaultBranchId });
        empty.Count.ShouldBe(0);
        empty.Data.ShouldBeEmpty();
    }
}