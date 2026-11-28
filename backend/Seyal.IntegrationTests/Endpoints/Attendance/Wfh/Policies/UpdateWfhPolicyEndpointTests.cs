using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Wfh;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Wfh;

public class UpdateWfhPolicyEndpointTests(SeyalAppFixture app) : WfhTestBase(app)
{
    [Theory, InlineData(4, HttpStatusCode.OK), InlineData(0, HttpStatusCode.BadRequest),
     InlineData(13, HttpStatusCode.BadRequest)]
    public async Task ResetMonthUpdateValidatesAndPersists(int resetMonth, HttpStatusCode expected)
    {
        var policy = await SeedPolicyAsync(period: WfhAllocationPeriod.Yearly);
        var token = await ExecuteDbContextAsync(db => db.WfhPolicies.AsNoTracking()
                                                        .Where(p => p.Id == policy.Id).Select(p => p.xmin.ToString())
                                                        .SingleAsync());
        var (response, _) = await CreateIdempotentClient()
                                .PATCHAsync<UpdateWfhPolicyEndpoint, UpdateWfhPolicyRequest, WfhPolicyResponse>(
                                    new()
                                    {
                                        Id = policy.Id, IfMatch = $"\"{token}\"", AllottedDays = 4,
                                        Period = WfhAllocationPeriod.Yearly, ResetMonth = resetMonth
                                    });
        response.StatusCode.ShouldBe(expected);
        (await ExecuteDbContextAsync(db => db.WfhPolicies.AsNoTracking().SingleAsync()))
            .ResetMonth.ShouldBe(expected == HttpStatusCode.OK ? resetMonth : 1);
    }

    [Fact]
    public async Task QuotaEditUpdatesPolicyImmediately()
    {
        var policy = await SeedPolicyAsync();
        var token = await ExecuteDbContextAsync(db => db.WfhPolicies.AsNoTracking()
                                                        .Where(p => p.Id == policy.Id).Select(p => p.xmin.ToString())
                                                        .SingleAsync());
        var (response, updated) = await CreateIdempotentClient()
                                      .PATCHAsync<UpdateWfhPolicyEndpoint, UpdateWfhPolicyRequest, WfhPolicyResponse>(
                                          new()
                                          {
                                              Id = policy.Id, IfMatch = $"\"{token}\"", AllottedDays = 8,
                                              Period = WfhAllocationPeriod.Monthly
                                          });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        updated.AllottedDays.ShouldBe(8);
        var stored =
            await ExecuteDbContextAsync(db => db.WfhPolicies.AsNoTracking().SingleAsync(p => p.Id == policy.Id));
        WfhRules.EffectiveAllottedDays(stored, new(2026, 10, 30)).ShouldBe(8);
        WfhRules.EffectiveAllottedDays(stored, new(2026, 11, 1)).ShouldBe(8);
    }
}