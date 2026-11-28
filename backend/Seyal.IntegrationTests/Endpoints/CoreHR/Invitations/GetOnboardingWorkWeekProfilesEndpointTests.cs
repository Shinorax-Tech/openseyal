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

public class GetOnboardingWorkWeekProfilesEndpointTests(SeyalAppFixture app) : OnboardingTestBase(app)
{
    [Theory, InlineData("empty-branch", HttpStatusCode.BadRequest),
     InlineData("unknown-branch", HttpStatusCode.NotFound), InlineData("invalid-department", HttpStatusCode.BadRequest),
     InlineData("no-permission", HttpStatusCode.Forbidden), InlineData("outside-scope", HttpStatusCode.Forbidden),
     InlineData("invalid-filter", HttpStatusCode.BadRequest), InlineData("invalid-sort", HttpStatusCode.BadRequest),
     InlineData("invalid-page", HttpStatusCode.BadRequest)]
    public async Task InvalidRequest_ReturnsExpectedStatus(string scenario, HttpStatusCode expected)
    {
        var client = CreateClient();
        var req = new GetOnboardingWorkWeekProfilesRequest { BranchId = DefaultBranchId };

        switch (scenario)
        {
            case "empty-branch":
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
                .GETAsync<GetOnboardingWorkWeekProfilesEndpoint, GetOnboardingWorkWeekProfilesRequest, EmptyResponse>(
                    req);
        response.StatusCode.ShouldBe(expected);
    }

    [Theory, InlineData(true, null), InlineData(false, null), InlineData(true, "Name desc"),
     InlineData(false, "Name desc")]
    public async Task OptionalBranch_PagesAllOrLocalThenGlobal_ExcludesDeleted(bool selectBranch,
                                                                               string? order)
    {
        var seeded = await SeedScheduleOptionsAsync(false);
        var local = order == null ? seeded.Local : seeded.Local.Reverse().ToArray();
        var expected = selectBranch
                           ? local.Append(seeded.Global).ToArray()
                           : order == null
                               ? new[] { seeded.Global, seeded.Other }.Concat(local).ToArray()
                               : local.Concat([seeded.Other, seeded.Global]).ToArray();
        var client = CreateClient();

        for (var i = 0; i < expected.Length; i++)
        {
            var (response, page) = await client.GETAsync<GetOnboardingWorkWeekProfilesEndpoint,
                                       GetOnboardingWorkWeekProfilesRequest, Paging<OnboardingOption>>(
                                       new()
                                       {
                                           BranchId = selectBranch ? DefaultBranchId : null,
                                           Filter = "Name=*Picker", OrderBy = order, Page = i + 1, PageSize = 1
                                       });
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            page.Count.ShouldBe(expected.Length);
            page.Data.Select(o => o.Id).ShouldBe([expected[i]]);
        }
    }

    [Theory, InlineData(AppPermissions.EmployeesManage), InlineData(AppPermissions.OrganizationManage)]
    public async Task NoBranch_UsesPermissionScope_IncludingOrganizationDefaults(string permission)
    {
        var seeded = await SeedScheduleOptionsAsync(false);
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-Permissions", permission);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(new[] { new PermissionScopeClaim(permission, false, [DefaultBranchId]) }));
        });
        var (response, page) = await client.GETAsync<GetOnboardingWorkWeekProfilesEndpoint,
                                   GetOnboardingWorkWeekProfilesRequest, Paging<OnboardingOption>>(
                                   new() { Filter = "Name=*Picker" });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Count.ShouldBe(3);
        page.Data.Select(o => o.Id).ShouldBe(new[] { seeded.Global }.Concat(seeded.Local));
    }

    [Theory, InlineData(true, "BranchId", null), InlineData(false, "BranchId", null),
     InlineData(true, "__organizationWide", null), InlineData(true, null, "__organizationWide=true")]
    public async Task InternalScopeFields_AreNotPublicGridFields(bool selectBranch, string? order, string? filter)
    {
        var (response, _) = await CreateClient().GETAsync<GetOnboardingWorkWeekProfilesEndpoint,
                                GetOnboardingWorkWeekProfilesRequest, EmptyResponse>(
                                new()
                                {
                                    BranchId = selectBranch ? DefaultBranchId : null,
                                    OrderBy = order, Filter = filter
                                });
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task DepartmentWithoutBranch_ReturnsBadRequest()
    {
        var (response, _) = await CreateClient().GETAsync<GetOnboardingWorkWeekProfilesEndpoint,
                                GetOnboardingWorkWeekProfilesRequest, EmptyResponse>(
                                new() { DepartmentId = Guid.NewGuid() });
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory, InlineData(AppPermissions.EmployeesManage), InlineData(AppPermissions.OrganizationManage)]
    public async Task Discovery_IncludesBranchAndOrganizationDefaults_ExcludesOtherBranchesAndDeleted(string permission)
    {
        var assignment = await RequestAsync();
        var visible = await ExecuteDbContextAsync(async db =>
        {
            var other = new Branch { OrganizationId = DefaultOrganizationId, Name = "Other", Code = "OTHER" };
            var local =
                new WorkWeekProfile
                    { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Local" };
            db.AddRange(
                other,
                local,
                new WorkWeekProfile
                    { OrganizationId = DefaultOrganizationId, BranchId = other.Id, Name = "Other branch" },
                new WorkWeekProfile
                {
                    OrganizationId = DefaultOrganizationId, Name = "Deleted",
                    DeletedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                });
            await db.SaveChangesAsync();

            return local.Id;
        });
        var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-Permissions", permission));
        var (response, page) = await client.GETAsync<GetOnboardingWorkWeekProfilesEndpoint,
                                   GetOnboardingWorkWeekProfilesRequest, Paging<OnboardingOption>>(
                                   new() { BranchId = DefaultBranchId });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Select(d => d.Id).ShouldContain(visible);
        page.Data.Select(d => d.Id).ShouldContain(assignment.InitialAssignment.WorkWeekProfileId);
        page.Data.Any(d => d.Name is "Other branch" or "Deleted").ShouldBeFalse();
    }
}