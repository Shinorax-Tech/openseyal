using System.Net;
using System.Text.Json;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.Wfh;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Wfh;

public class GetWfhPolicyEndpointTests(SeyalAppFixture app) : WfhTestBase(app)
{
    [Fact]
    public async Task ReturnsPolicyAndToken()
    {
        var policy = await SeedPolicyAsync();
        var (response, body) = await CreateClient()
                                   .GETAsync<GetWfhPolicyEndpoint, GetWfhPolicyRequest, WfhPolicyResponse>(
                                       new() { Id = policy.Id });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.Id.ShouldBe(policy.Id);
        body.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        response.Headers.ETag?.Tag.ShouldBe($"\"{body.ConcurrencyToken}\"");
    }

    [Fact]
    public async Task DeletedPolicy_ReadTokenThroughApi_EnablesRestore()
    {
        var policy = new WfhPolicy { OrganizationId = DefaultOrganizationId, AllottedDays = 4 };
        await ExecuteDbContextAsync(async db =>
        {
            db.WfhPolicies.Add(policy);
            await db.SaveChangesAsync();
        });
        var originalToken = policy.xmin.ToString();
        var deleted = await CreateIdempotentClient().DELETEAsync<DeleteWfhPolicyEndpoint, DeleteWfhPolicyRequest>(
                          new() { Id = policy.Id, IfMatch = $"\"{originalToken}\"" });
        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var client = CreateClient();
        var (hidden, _) =
            await client.GETAsync<GetWfhPolicyEndpoint, GetWfhPolicyRequest, WfhPolicyResponse>(
                new() { Id = policy.Id });
        hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var (_, activePage) =
            await client.GETAsync<ListWfhPoliciesEndpoint, WfhPolicyListQuery, Paging<WfhPolicyResponse>>(new());
        activePage.Count.ShouldBe(0);

        var (read, body) = await client.GETAsync<GetWfhPolicyEndpoint, GetWfhPolicyRequest, WfhPolicyResponse>(
                               new() { Id = policy.Id, IncludeDeleted = true });
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.DeletedAt.ShouldNotBeNull();
        body.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        body.ConcurrencyToken.ShouldNotBe(originalToken);
        var (listed, page) =
            await client.GETAsync<ListWfhPoliciesEndpoint, WfhPolicyListQuery, Paging<WfhPolicyResponse>>(
                new() { IncludeDeleted = true, Filter = "DeletedAt!=null" });
        listed.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Count.ShouldBe(1);
        var row = page.Data.Single();
        row.Id.ShouldBe(policy.Id);
        row.DeletedAt.ShouldBe(body.DeletedAt);
        row.ConcurrencyToken.ShouldBe(body.ConcurrencyToken);

        var (stale, _) = await CreateIdempotentClient()
                             .POSTAsync<RestoreWfhPolicyEndpoint, RestoreWfhPolicyRequest, WfhPolicyResponse>(
                                 new() { Id = policy.Id, IfMatch = $"\"{originalToken}\"" });
        stale.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        var (restored, result) = await CreateIdempotentClient()
                                     .POSTAsync<RestoreWfhPolicyEndpoint, RestoreWfhPolicyRequest, WfhPolicyResponse>(
                                         new() { Id = policy.Id, IfMatch = $"\"{row.ConcurrencyToken}\"" });
        restored.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.DeletedAt.ShouldBeNull();
        result.ConcurrencyToken.ShouldNotBe(row.ConcurrencyToken);
    }

    [Fact]
    public async Task IncludeDeleted_PreservesBranchScope()
    {
        var policy = new WfhPolicy { OrganizationId = DefaultOrganizationId, AllottedDays = 4 };
        policy.BranchId = DefaultBranchId;
        await ExecuteDbContextAsync(async db =>
        {
            db.WfhPolicies.Add(policy);
            await db.SaveChangesAsync();
            db.WfhPolicies.Remove(policy);
            await db.SaveChangesAsync();
        });
        var permission = AppPermissions.AttendanceRead;
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-Permissions", permission);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[]
                    {
                        new PermissionScopeClaim(permission, false, [Guid.NewGuid()])
                    }));
        });
        var (read, _) = await client.GETAsync<GetWfhPolicyEndpoint, GetWfhPolicyRequest, WfhPolicyResponse>(
                            new() { Id = policy.Id, IncludeDeleted = true });
        read.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var (listed, page) =
            await client.GETAsync<ListWfhPoliciesEndpoint, WfhPolicyListQuery, Paging<WfhPolicyResponse>>(
                new() { IncludeDeleted = true });
        listed.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Count.ShouldBe(0);
        page.Data.ShouldBeEmpty();
    }
}