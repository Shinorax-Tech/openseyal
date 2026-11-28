using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Resignations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Resignations;

public class CreateMyResignationTests(SeyalAppFixture app) : ResignationTestBase(app)
{
    [Fact]
    public async Task CreateMyResignation_MissingKeyAndReplay_EnforcesIdempotency()
    {
        var input = new CreateMyResignationRequest
            { RequestedLastWorkingDay = Today.AddDays(30), Reason = "Planned exit" };
        var (missing, _) = await CreateClient()
                               .POSTAsync<CreateMyResignationEndpoint, CreateMyResignationRequest,
                                   EmptyResponse>(input);
        missing.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var client = CreateIdempotentClient();
        var (first, created) =
            await client.POSTAsync<CreateMyResignationEndpoint, CreateMyResignationRequest, ResignationResponse>(input);
        first.StatusCode.ShouldBe(HttpStatusCode.Created);
        var (replay, repeated) =
            await client.POSTAsync<CreateMyResignationEndpoint, CreateMyResignationRequest, ResignationResponse>(input);
        replay.StatusCode.ShouldBe(HttpStatusCode.Created);
        repeated.Id.ShouldBe(created.Id);
        await ExecuteDbContextAsync(async db => (await db.ResignationRequests.AsNoTracking().CountAsync()).ShouldBe(1));
    }

    [Fact]
    public async Task CreateMyResignation_WithBranchPolicy_SnapshotsNoticeAndPreventsDuplicate()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.ResignationPolicies.AddRange(
                new ResignationPolicy { OrganizationId = DefaultOrganizationId, RequiredNoticeDays = 60 },
                new ResignationPolicy
                    { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, RequiredNoticeDays = 90 });
            await db.SaveChangesAsync();
        });
        var request = await SubmitAsync(45);
        request.Status.ShouldBe(ResignationStatus.Pending);
        request.NoticeDate.ShouldBe(Today);
        request.BranchId.ShouldBe(DefaultBranchId);
        request.NoticePeriodDaysRequired.ShouldBe(90);
        request.NoticePeriodDaysServed.ShouldBe(45);
        var (duplicate, _) = await CreateIdempotentClient()
                                 .POSTAsync<CreateMyResignationEndpoint, CreateMyResignationRequest, EmptyResponse>(
                                     new() { RequestedLastWorkingDay = Today.AddDays(30), Reason = "Duplicate" });
        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await ExecuteDbContextAsync(async db =>
        {
            var policy = await db.ResignationPolicies.SingleAsync(p => p.BranchId == DefaultBranchId);
            policy.RequiredNoticeDays = 10;
            await db.SaveChangesAsync();
            (await db.ResignationRequests.AsNoTracking().SingleAsync()).NoticePeriodDaysRequired.ShouldBe(90);
        });
    }

    [Fact]
    public async Task CreateMyResignation_ConcurrentSubmissions_CreatesExactlyOneRequest()
    {
        async Task<HttpStatusCode> Submit()
            => (await CreateIdempotentClient()
                    .POSTAsync<CreateMyResignationEndpoint, CreateMyResignationRequest, EmptyResponse>(
                        new()
                            { RequestedLastWorkingDay = Today.AddDays(30), Reason = "Concurrent request" })).Response
                .StatusCode;

        var results = await Task.WhenAll(Submit(), Submit());
        results.Count(s => s == HttpStatusCode.Created).ShouldBe(1);
        results.Count(s => s == HttpStatusCode.Conflict).ShouldBe(1);
        await ExecuteDbContextAsync(async db => (await db.ResignationRequests.AsNoTracking().CountAsync()).ShouldBe(1));
    }
}