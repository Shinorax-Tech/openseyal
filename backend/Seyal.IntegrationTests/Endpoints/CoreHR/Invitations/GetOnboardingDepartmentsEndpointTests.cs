using System.Net;
using System.Text.Json;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Invitations;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Invitations;

public class GetOnboardingDepartmentsEndpointTests(SeyalAppFixture app) : OnboardingTestBase(app)
{
    [Theory, InlineData("missing-branch", HttpStatusCode.BadRequest),
     InlineData("unknown-branch", HttpStatusCode.NotFound), InlineData("invalid-department", HttpStatusCode.BadRequest),
     InlineData("no-permission", HttpStatusCode.Forbidden), InlineData("outside-scope", HttpStatusCode.Forbidden),
     InlineData("invalid-filter", HttpStatusCode.BadRequest), InlineData("invalid-sort", HttpStatusCode.BadRequest),
     InlineData("invalid-page", HttpStatusCode.BadRequest)]
    public async Task InvalidRequest_ReturnsExpectedStatus(string scenario, HttpStatusCode expected)
    {
        var client = CreateClient();
        var req = new GetOnboardingDepartmentsRequest { BranchId = DefaultBranchId };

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
            await client
                .GETAsync<GetOnboardingDepartmentsEndpoint, GetOnboardingDepartmentsRequest, EmptyResponse>(req);
        response.StatusCode.ShouldBe(expected);
    }

    [Fact]
    public async Task DepartmentFilteringAndPaging_DoesNotAffectShiftLookup()
    {
        await RequestAsync();
        await ExecuteDbContextAsync(async db =>
        {
            db.Departments.AddRange(
                Enumerable.Range(1, 12).Select(i => new Department
                {
                    OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = $"Engineering {i:00}"
                }));
            await db.SaveChangesAsync();
        });
        var client = CreateClient();
        var (response, departments) = await client.GETAsync<GetOnboardingDepartmentsEndpoint,
                                          GetOnboardingDepartmentsRequest, Paging<OnboardingOption>>(
                                          new()
                                          {
                                              BranchId = DefaultBranchId, Filter = "Name=*Engineering", Page = 2,
                                              PageSize = 10
                                          });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        departments.Count.ShouldBe(12);
        departments.Data.Select(d => d.Name).ShouldBe(["Engineering 11", "Engineering 12"]);
        var (shiftResponse, shifts) = await client.GETAsync<GetOnboardingShiftsEndpoint,
                                          GetOnboardingShiftsRequest, Paging<OnboardingOption>>(
                                          new() { BranchId = DefaultBranchId });
        shiftResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        shifts.Data.ShouldNotBeEmpty();
        shifts.Data.Any(s => s.Name.StartsWith("Onboarding shift")).ShouldBeTrue();

        var (_, descending) = await client.GETAsync<GetOnboardingDepartmentsEndpoint,
                                  GetOnboardingDepartmentsRequest, Paging<OnboardingOption>>(
                                  new()
                                  {
                                      BranchId = DefaultBranchId, Filter = "Name=*Engineering", OrderBy = "Name desc",
                                      PageSize = 2
                                  });
        descending.Count.ShouldBe(12);
        descending.Data.Select(d => d.Name).ShouldBe(["Engineering 12", "Engineering 11"]);
    }

    [Fact]
    public async Task DeletedAndOtherBranchDepartments_AreExcluded()
    {
        var assignment = await RequestAsync();
        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Other", Code = "OTHER" };
            db.Add(branch);
            db.Departments.AddRange(
                new Department { OrganizationId = DefaultOrganizationId, BranchId = branch.Id, Name = "Other branch" },
                new Department
                {
                    OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Deleted",
                    DeletedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                });
            await db.SaveChangesAsync();
        });
        var (response, page) = await CreateClient().GETAsync<GetOnboardingDepartmentsEndpoint,
                                   GetOnboardingDepartmentsRequest, Paging<OnboardingOption>>(
                                   new() { BranchId = DefaultBranchId });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Select(d => d.Id).ShouldBe([assignment.InitialAssignment.DepartmentId]);
        var (unknownBranchResponse, _) = await CreateClient().GETAsync<GetOnboardingDepartmentsEndpoint,
                                             GetOnboardingDepartmentsRequest, EmptyResponse>(
                                             new() { BranchId = Guid.NewGuid() });
        unknownBranchResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}