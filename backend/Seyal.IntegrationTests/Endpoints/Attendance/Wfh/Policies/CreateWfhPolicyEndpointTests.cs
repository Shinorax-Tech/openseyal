using System.Net;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Wfh;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Wfh;

public class CreateWfhPolicyEndpointTests(SeyalAppFixture app) : WfhTestBase(app)
{
    [Fact]
    public async Task CreatesOrganizationDefault()
    {
        var client = CreateIdempotentClient();
        var (response, policy) =
            await client.POSTAsync<CreateWfhPolicyEndpoint, CreateWfhPolicyRequest, WfhPolicyResponse>(
                new() { AllottedDays = 4 });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        policy.BranchId.ShouldBeNull();
        policy.ResetMonth.ShouldBe(1);
        (await ExecuteDbContextAsync(db => db.WfhPolicies.AsNoTracking().CountAsync())).ShouldBe(1);
    }

    [Fact]
    public async Task CustomYearlyResetMonthRoundTripsThroughPolicyReads()
    {
        var (response, policy) = await CreateIdempotentClient()
                                     .POSTAsync<CreateWfhPolicyEndpoint, CreateWfhPolicyRequest, WfhPolicyResponse>(
                                         new()
                                         {
                                             AllottedDays = 24, Period = WfhAllocationPeriod.Yearly, ResetMonth = 4
                                         });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        policy.ResetMonth.ShouldBe(4);
        var (_, detail) = await CreateClient()
                              .GETAsync<GetWfhPolicyEndpoint, GetWfhPolicyRequest, WfhPolicyResponse>(
                                  new() { Id = policy.Id });
        detail.ResetMonth.ShouldBe(4);
        var (_, page) = await CreateClient()
                            .GETAsync<ListWfhPoliciesEndpoint, WfhPolicyListQuery, Paging<WfhPolicyResponse>>(
                                new() { Filter = "resetMonth=4" });
        page.Count.ShouldBe(1);
        page.Data.Single().ResetMonth.ShouldBe(4);
        (await ExecuteDbContextAsync(db => db.WfhPolicies.AsNoTracking().SingleAsync())).ResetMonth.ShouldBe(4);
    }

    [Theory, InlineData(0), InlineData(13)]
    public async Task InvalidResetMonthIsRejected(int resetMonth)
    {
        var (response, _) = await CreateIdempotentClient()
                                .POSTAsync<CreateWfhPolicyEndpoint, CreateWfhPolicyRequest, WfhPolicyResponse>(
                                    new() { Period = WfhAllocationPeriod.Yearly, ResetMonth = resetMonth });
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ExecuteDbContextAsync(db => db.WfhPolicies.AsNoTracking().CountAsync())).ShouldBe(0);
    }
}