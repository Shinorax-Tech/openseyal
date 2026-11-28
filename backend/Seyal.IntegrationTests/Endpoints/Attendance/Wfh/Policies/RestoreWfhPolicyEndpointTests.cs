using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.Wfh;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Wfh;

public class RestoreWfhPolicyEndpointTests(SeyalAppFixture app) : WfhTestBase(app)
{
    [Fact]
    public async Task RestoresSoftDeletedPolicyWithRefreshedToken()
    {
        var policy = await SeedPolicyAsync();
        var originalToken = await ExecuteDbContextAsync(db => db.WfhPolicies.AsNoTracking()
                                                                .Where(p => p.Id == policy.Id)
                                                                .Select(p => p.xmin.ToString()).SingleAsync());
        var delete = await CreateIdempotentClient().DELETEAsync<DeleteWfhPolicyEndpoint, DeleteWfhPolicyRequest>(
                         new() { Id = policy.Id, IfMatch = $"\"{originalToken}\"" });
        delete.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var deletedToken = await ExecuteDbContextAsync(db => db.WfhPolicies.IgnoreQueryFilters(["SoftDelete"])
                                                               .Where(p => p.Id == policy.Id)
                                                               .Select(p => p.xmin.ToString()).SingleAsync());

        var (response, restored) = await CreateIdempotentClient()
                                       .POSTAsync<RestoreWfhPolicyEndpoint, RestoreWfhPolicyRequest, WfhPolicyResponse>(
                                           new() { Id = policy.Id, IfMatch = $"\"{deletedToken}\"" });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        restored.Id.ShouldBe(policy.Id);
        restored.DeletedAt.ShouldBeNull();
        restored.ConcurrencyToken.ShouldNotBe(deletedToken);
    }

    [Fact]
    public async Task RestoreRejectsDuplicateActivePolicy()
    {
        var deleted = await SeedPolicyAsync();
        var other = new WfhPolicy
        {
            OrganizationId = DefaultOrganizationId,
            AllottedDays = 4,
            BranchId = DefaultBranchId
        };

        // The first policy is the organization default; delete it, then create an active default policy.
        var token = await ExecuteDbContextAsync(db => db.WfhPolicies.AsNoTracking()
                                                        .Where(p => p.Id == deleted.Id).Select(p => p.xmin.ToString())
                                                        .SingleAsync());
        (await CreateIdempotentClient().DELETEAsync<DeleteWfhPolicyEndpoint, DeleteWfhPolicyRequest>(
             new() { Id = deleted.Id, IfMatch = $"\"{token}\"" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        other.BranchId = null;
        await ExecuteDbContextAsync(async db =>
        {
            db.WfhPolicies.Add(other);
            await db.SaveChangesAsync();
        });
        var deletedToken = await ExecuteDbContextAsync(db => db.WfhPolicies.IgnoreQueryFilters(["SoftDelete"])
                                                               .Where(p => p.Id == deleted.Id)
                                                               .Select(p => p.xmin.ToString()).SingleAsync());

        var (response, _) = await CreateIdempotentClient()
                                .POSTAsync<RestoreWfhPolicyEndpoint, RestoreWfhPolicyRequest, WfhPolicyResponse>(
                                    new() { Id = deleted.Id, IfMatch = $"\"{deletedToken}\"" });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task RestoreRejectsStaleConcurrencyToken()
    {
        var policy = await SeedPolicyAsync();
        var token = await ExecuteDbContextAsync(db => db.WfhPolicies.AsNoTracking()
                                                        .Where(p => p.Id == policy.Id).Select(p => p.xmin.ToString())
                                                        .SingleAsync());
        (await CreateIdempotentClient().DELETEAsync<DeleteWfhPolicyEndpoint, DeleteWfhPolicyRequest>(
             new() { Id = policy.Id, IfMatch = $"\"{token}\"" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var (response, _) = await CreateIdempotentClient()
                                .POSTAsync<RestoreWfhPolicyEndpoint, RestoreWfhPolicyRequest, WfhPolicyResponse>(
                                    new() { Id = policy.Id, IfMatch = $"\"{token}\"" });

        response.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }
}