using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Features.Attendance.Wfh;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Wfh;

public class DeleteWfhPolicyEndpointTests(SeyalAppFixture app) : WfhTestBase(app)
{
    [Fact]
    public async Task SoftDeletesPolicy()
    {
        var policy = await SeedPolicyAsync();
        var token = await ExecuteDbContextAsync(db => db.WfhPolicies.AsNoTracking()
                                                        .Where(p => p.Id == policy.Id).Select(p => p.xmin.ToString())
                                                        .SingleAsync());
        var response = await CreateIdempotentClient().DELETEAsync<DeleteWfhPolicyEndpoint, DeleteWfhPolicyRequest>(
                           new() { Id = policy.Id, IfMatch = $"\"{token}\"" });
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ExecuteDbContextAsync(db => db.WfhPolicies.AsNoTracking().CountAsync())).ShouldBe(0);
    }
}