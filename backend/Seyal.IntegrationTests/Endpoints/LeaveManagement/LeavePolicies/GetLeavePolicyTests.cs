using System.Net;
using System.Text.Json;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;
using Seyal.Features.LeaveManagement.LeavePolicies;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.LeavePolicies;

public class GetLeavePolicyTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetLeavePolicy_ExistingPolicy_ReturnsPolicy()
    {
        // Arrange
        var policyId = Guid.NewGuid();
        var xminToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var policy = new LeavePolicy
            {
                Id = policyId,
                OrganizationId = DefaultOrganizationId,
                Type = LeavePolicyType.Sick,
                AccrualRate = 1.0m,
                Frequency = AccrualFrequency.Monthly,
                MaxBalance = 20,
                MaxCarryForward = 5,
                ResetMonth = 1
            };
            db.LeavePolicies.Add(policy);
            await db.SaveChangesAsync();
            xminToken = policy.xmin.ToString();
        });

        var req = new GetLeavePolicyRequest { Id = policyId };

        var client = CreateClient();

        // Act
        var (rsp, res) = await client.GETAsync<GetLeavePolicyEndpoint, GetLeavePolicyRequest, LeavePolicyResponse>(req);

        // Assert
        rsp.IsSuccessStatusCode.ShouldBeTrue();
        res.ShouldNotBeNull();
        res.Id.ShouldBe(policyId);
        res.Type.ShouldBe(LeavePolicyType.Sick);
        res.AccrualRate.ShouldBe(1.0m);
        res.ConcurrencyToken.ShouldBe(xminToken);
    }

    [Fact]
    public async Task GetLeavePolicy_NonExistent_ReturnsNotFound()
    {
        // Arrange
        var req = new GetLeavePolicyRequest { Id = Guid.NewGuid() };

        var client = CreateClient();

        // Act
        var (rsp, _) = await client.GETAsync<GetLeavePolicyEndpoint, GetLeavePolicyRequest, LeavePolicyResponse>(req);

        // Assert
        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeletedPolicy_ReadTokenThroughApi_EnablesRestore()
    {
        var policy = new LeavePolicy
        {
            OrganizationId = DefaultOrganizationId, Type = LeavePolicyType.Sick, Frequency = AccrualFrequency.Monthly
        };
        await ExecuteDbContextAsync(async db =>
        {
            db.LeavePolicies.Add(policy);
            await db.SaveChangesAsync();
        });
        var originalToken = policy.xmin.ToString();
        var deleted = await CreateIdempotentClient().DELETEAsync<DeleteLeavePolicyEndpoint, DeleteLeavePolicyRequest>(
                          new() { Id = policy.Id, IfMatch = $"\"{originalToken}\"" });
        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var client = CreateClient();
        var (hidden, _) =
            await client.GETAsync<GetLeavePolicyEndpoint, GetLeavePolicyRequest, LeavePolicyResponse>(
                new() { Id = policy.Id });
        hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var (_, activePage) =
            await client.GETAsync<ListLeavePoliciesEndpoint, ListLeavePoliciesRequest, Paging<LeavePolicyResponse>>(
                new());
        activePage.Count.ShouldBe(0);

        var (read, body) = await client.GETAsync<GetLeavePolicyEndpoint, GetLeavePolicyRequest, LeavePolicyResponse>(
                               new() { Id = policy.Id, IncludeDeleted = true });
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.DeletedAt.ShouldNotBeNull();
        body.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        body.ConcurrencyToken.ShouldNotBe(originalToken);
        var (listed, page) =
            await client.GETAsync<ListLeavePoliciesEndpoint, ListLeavePoliciesRequest, Paging<LeavePolicyResponse>>(
                new() { IncludeDeleted = true, Filter = "DeletedAt!=null" });
        listed.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Count.ShouldBe(1);
        var row = page.Data.Single();
        row.Id.ShouldBe(policy.Id);
        row.DeletedAt.ShouldBe(body.DeletedAt);
        row.ConcurrencyToken.ShouldBe(body.ConcurrencyToken);

        var (stale, _) = await CreateIdempotentClient()
                             .POSTAsync<RestoreLeavePolicyEndpoint, RestoreLeavePolicyRequest, LeavePolicyResponse>(
                                 new() { Id = policy.Id, IfMatch = $"\"{originalToken}\"" });
        stale.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        var (restored, result) = await CreateIdempotentClient()
                                     .POSTAsync<RestoreLeavePolicyEndpoint, RestoreLeavePolicyRequest,
                                         LeavePolicyResponse>(
                                         new() { Id = policy.Id, IfMatch = $"\"{row.ConcurrencyToken}\"" });
        restored.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.DeletedAt.ShouldBeNull();
        result.ConcurrencyToken.ShouldNotBe(row.ConcurrencyToken);
    }

    [Fact]
    public async Task IncludeDeleted_PreservesBranchScope()
    {
        var policy = new LeavePolicy
        {
            OrganizationId = DefaultOrganizationId, Type = LeavePolicyType.Sick, Frequency = AccrualFrequency.Monthly
        };
        policy.BranchId = DefaultBranchId;
        await ExecuteDbContextAsync(async db =>
        {
            db.LeavePolicies.Add(policy);
            await db.SaveChangesAsync();
            db.LeavePolicies.Remove(policy);
            await db.SaveChangesAsync();
        });
        var permission = AppPermissions.LeavesRead;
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
        var (read, _) = await client.GETAsync<GetLeavePolicyEndpoint, GetLeavePolicyRequest, LeavePolicyResponse>(
                            new() { Id = policy.Id, IncludeDeleted = true });
        read.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var (listed, page) =
            await client.GETAsync<ListLeavePoliciesEndpoint, ListLeavePoliciesRequest, Paging<LeavePolicyResponse>>(
                new() { IncludeDeleted = true });
        listed.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Count.ShouldBe(0);
        page.Data.ShouldBeEmpty();
    }
}