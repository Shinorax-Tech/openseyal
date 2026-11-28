using System.Net;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Moq;
using Seyal.Data;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Approvals;

public class GetApprovalInboxEndpointTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Theory, InlineData(1), InlineData(10)]
    public async Task MixedInboxUsesTwoQueriesRegardlessOfPageSize(int pageSize)
    {
        await SubmitAsync(ApprovalRequestType.Leave);
        await SubmitAsync(ApprovalRequestType.Wfh, 4);
        await SubmitAsync(ApprovalRequestType.ReimbursementClaim);
        await ExecuteDbContextAsync(async source =>
        {
            var capture = new SqlQueryCapture();
            var options = new DbContextOptionsBuilder<AppDbContext>(
                    (DbContextOptions<AppDbContext>)source.GetService<IDbContextOptions>()).AddInterceptors(capture)
                .Options;
            await using var db = new AppDbContext(options) { CurrentOrganizationId = DefaultOrganizationId };
            var actor = new Mock<ICurrentUserService> { CallBase = true };
            actor.SetupGet(u => u.OrganizationId).Returns(DefaultOrganizationId);
            actor.SetupGet(u => u.EmployeeId).Returns(DefaultApproverId);
            actor.Setup(u => u.GetScope(It.IsAny<string>())).Returns(UserPermissionScope.None);
            var endpoint = Factory.Create<GetApprovalInboxEndpoint>(db, actor.Object);
            await endpoint.HandleAsync(new() { PageSize = pageSize }, default);
            endpoint.Response.Count.ShouldBe(3);
            capture.Queries.Count.ShouldBe(2); // SQL count and page, with no per-item history.
            capture.Queries[0].ShouldContain("UNION ALL");
            capture.Queries[1].ShouldContain("LIMIT");
        });
    }

    [Fact]
    public async Task MixedInboxPagesAndFiltersBeforeCounting()
    {
        var requests = new List<Guid>();
        foreach (var type in Enum.GetValues<ApprovalRequestType>())
            requests.Add((await SubmitAsync(type, type == ApprovalRequestType.Wfh ? 4 : 3)).Id);
        var client = Reviewer();
        var (http, page) =
            await client.GETAsync<GetApprovalInboxEndpoint, GetApprovalInboxRequest, Paging<ApprovalInboxItem>>(
                new() { PageSize = 2, OrderBy = "RequestType" });
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        page.Count.ShouldBe(5);
        page.Data.Count().ShouldBe(2);
        page.Data.ShouldAllBe(r
            => requests.Contains(r.TargetRequestId) && r.CanApprove && r.CurrentApprovalId == r.ApprovalId);
        page.Data.ShouldAllBe(r => r.MyApprovalStepConcurrencyToken != null && r.ApprovalSteps.Count == 0);

        var (_, filtered) =
            await client.GETAsync<GetApprovalInboxEndpoint, GetApprovalInboxRequest, Paging<ApprovalInboxItem>>(
                new() { Filter = "RequestType=ReimbursementClaim", PageSize = 1 });
        filtered.Count.ShouldBe(1);
        filtered.Data.Single().RequestType.ShouldBe(ApprovalRequestType.ReimbursementClaim);

        var (_, secondPage) =
            await client.GETAsync<GetApprovalInboxEndpoint, GetApprovalInboxRequest, Paging<ApprovalInboxItem>>(
                new() { Page = 2, PageSize = 2, OrderBy = "RequestType" });
        secondPage.Count.ShouldBe(5);
        secondPage.Data.Select(r => r.ApprovalId).Intersect(page.Data.Select(r => r.ApprovalId)).ShouldBeEmpty();
    }

    [Fact]
    public async Task PartialVoteMovesFromAssignedToReviewedWhileSiblingStillHasAssignment()
    {
        var request = await SubmitAsync(ApprovalRequestType.Leave);
        (await DecideAsync(ApprovalRequestType.Leave, request.Id, request.Token)).StatusCode
            .ShouldBe(HttpStatusCode.OK);
        var client = Reviewer();
        var (_, assigned) =
            await client.GETAsync<GetApprovalInboxEndpoint, GetApprovalInboxRequest, Paging<ApprovalInboxItem>>(new());
        assigned.Count.ShouldBe(0);
        var (_, reviewed) =
            await client.GETAsync<GetApprovalInboxEndpoint, GetApprovalInboxRequest, Paging<ApprovalInboxItem>>(
                new() { View = ApprovalInboxView.Reviewed });
        reviewed.Count.ShouldBe(1);
        reviewed.Data.Single().RoundStatus.ShouldBe(ApprovalRoundStatus.Pending);
        reviewed.Data.Single().CanApprove.ShouldBeFalse();
        var (_, sibling) = await Reviewer(true)
                               .GETAsync<GetApprovalInboxEndpoint, GetApprovalInboxRequest, Paging<ApprovalInboxItem>>(
                                   new());
        sibling.Count.ShouldBe(1);
    }

    [Fact]
    public async Task OverrideViewRequiresBothScopedPermissionsAndReviewedIncludesOverrides()
    {
        var request = await SubmitAsync(ApprovalRequestType.Wfh);
        var (_, none) = await Reviewer()
                            .GETAsync<GetApprovalInboxEndpoint, GetApprovalInboxRequest, Paging<ApprovalInboxItem>>(
                                new() { View = ApprovalInboxView.Overrides });
        none.Count.ShouldBe(0);
        var admin = CreateClient();
        var (_, available) =
            await admin.GETAsync<GetApprovalInboxEndpoint, GetApprovalInboxRequest, Paging<ApprovalInboxItem>>(
                new() { View = ApprovalInboxView.Overrides });
        available.Count.ShouldBe(1);
        var (http, _) = await CreateIdempotentClient()
                            .POSTAsync<CreateApprovalOverrideEndpoint, ApprovalDecisionRequest, ApprovalDetailResponse>(
                                new()
                                {
                                    ApprovalId = available.Data.Single().ApprovalId, IfMatch = $"\"{request.Token}\"",
                                    Decision = ApprovalDecision.Approve, Reason = "Administrative review"
                                });
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        var (_, reviewed) =
            await admin.GETAsync<GetApprovalInboxEndpoint, GetApprovalInboxRequest, Paging<ApprovalInboxItem>>(
                new() { View = ApprovalInboxView.Reviewed });
        reviewed.Count.ShouldBe(1);
        reviewed.Data.Single().RoundStatus.ShouldBe(ApprovalRoundStatus.Approved);
    }

    [Fact]
    public async Task InactiveApproverHasNoActionableInboxItems()
    {
        await SubmitAsync(ApprovalRequestType.Leave);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Employees.SingleAsync(e => e.Id == DefaultApproverId)).Status = EmployeeStatus.Inactive;
            await db.SaveChangesAsync();
        });
        var (_, page) = await Reviewer()
                            .GETAsync<GetApprovalInboxEndpoint, GetApprovalInboxRequest, Paging<ApprovalInboxItem>>(
                                new());
        page.Count.ShouldBe(0);
    }
}