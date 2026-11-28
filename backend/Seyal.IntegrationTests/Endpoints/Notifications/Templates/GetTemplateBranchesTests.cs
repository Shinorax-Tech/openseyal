using System.Net;
using System.Text.Json;
using FastEndpoints;
using Gridify;
using Seyal.Features.Notifications.Templates;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Notifications.Templates;

public class GetTemplateBranchesTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task Branches_TemplatePermissionOnly_ReturnsScopedSearchResults()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Permissions", "notification_templates.manage");
        client.DefaultRequestHeaders.Add(
            "X-Test-PermissionScopes",
            JsonSerializer.Serialize(
                new[]
                {
                    new
                    {
                        Permission = "notification_templates.manage", IsGlobal = false,
                        BranchIds = new[] { DefaultBranchId }
                    }
                }));
        var (rsp, result) =
            await client
                .GETAsync<GetTemplateBranchesEndpoint, GetTemplateBranchesRequest, Paging<TemplateBranchResponse>>(
                    new() { Page = 1, PageSize = 10, OrderBy = "name", Filter = "name!=no-such-branch" });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.Data.ShouldNotBeEmpty();
        result.Data.All(b => b.Id == DefaultBranchId).ShouldBeTrue();
        var (_, catalog) = await client.GETAsync<GetTemplateCatalogEndpoint, TemplateCatalogResponse>();
        catalog.CanManageOrganization.ShouldBeFalse();
    }
}