using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Moq;
using Seyal.Domain.Entities.Approvals;
using Seyal.Features.Approvals;
using Seyal.Features.Common.Schema;
using Seyal.Features.CoreHR.Resignations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Approvals;

public class ApprovalApiConsistencyTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static IEnumerable<object[]> Workflows
        => Enum.GetValues<ApprovalRequestType>()
               .Select(type => new object[] { type });

    public static IEnumerable<object[]> Decisions
        => Workflows.SelectMany(row =>
            new[] { new[] { row[0], true }, new[] { row[0], false } });

    public static IEnumerable<object[]> InvalidReasons
        => Workflows.SelectMany(row =>
            new[]
            {
                new[] { row[0], true, new string('x', 2001) },
                new[] { row[0], false, new string('x', 2001) },
                new[] { row[0], false, "" },
                new[] { row[0], false, "   " }
            });

    [Theory, MemberData(nameof(Decisions))]
    public async Task ParentTokenAcceptsDecisionAndPersists2000CharacterReason(ApprovalRequestType type, bool approve)
    {
        var request = await SubmitAsync(type);
        var reason = new string('x', 2000);

        // Give the step its own version to prove parent-token fallback binds EF to the step's actual xmin.
        await ExecuteDbContextAsync(async db =>
        {
            var step = await db.RequestApprovalSteps.SingleAsync(s => s.Round.TargetRequestId == request.Id &&
                                                                      s.Round.IsCurrent &&
                                                                      s.ApproverEmployeeId == DefaultApproverId);
            step.Comments = "Preparing review";
            await db.SaveChangesAsync();
        });
        (await StepTokenAsync(type, request.Id)).ShouldNotBe(request.Token);

        var response = await ReviewAsync(type, request.Id, request.Token, approve, reason);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var body = await ReadAsync<Resource>(response);
        body.ApprovalSteps.Count.ShouldBe(2);
        var reviewed = body.ApprovalSteps.Single(s => s.ApproverEmployeeId == DefaultApproverId);
        reviewed.Comments.ShouldBe(reason);
        reviewed.Status.ShouldBe(approve ? ApprovalStepStatus.Approved : ApprovalStepStatus.Rejected);
        reviewed.DecisionActorEmployeeId.ShouldBe(DefaultApproverId);
        reviewed.DecisionActorName.ShouldBe("Assigned Reviewer");
        body.ApprovalSteps.Where(s => s.DecisionActorEmployeeId == null)
            .ShouldAllBe(s => s.DecisionActorName == null);
        body.MyApprovalStepConcurrencyToken.ShouldBe(reviewed.ConcurrencyToken);
        await ExecuteDbContextAsync(async db =>
        {
            var persisted = await db.RequestApprovalSteps.AsNoTracking().SingleAsync(s => s.Id == reviewed.Id);
            persisted.Comments.ShouldBe(reason);

            if (!approve)
            {
                // Verify final rejection fields fit their database columns too.
                var detail = await ReadAsync<Resource>(await Reviewer().GetAsync($"{Path(type)}/{request.Id}"));
                detail.RejectedReason.ShouldBe(reason);
            }
        });
    }

    [Theory, MemberData(nameof(InvalidReasons))]
    public async Task InvalidReasonReturns400WithoutRecordingVote(ApprovalRequestType type, bool approve, string reason)
    {
        var request = await SubmitAsync(type);
        var token = await StepTokenAsync(type, request.Id);

        var response = await ReviewAsync(type, request.Id, token, approve, reason);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync());
        (await StepTokenAsync(type, request.Id)).ShouldBe(token);
        await ExecuteDbContextAsync(async db =>
            (await db.RequestApprovalSteps.AsNoTracking().Where(s => s.Round.TargetRequestId == request.Id)
                     .ToListAsync()).ShouldAllBe(s => s.Status == ApprovalStepStatus.Pending));
    }

    [Theory, MemberData(nameof(Workflows))]
    public async Task TokenMatchingNeitherVersionReturns412(ApprovalRequestType type)
    {
        var request = await SubmitAsync(type);
        var token = await StepTokenAsync(type, request.Id);
        var response = await ReviewAsync(type, request.Id, "0", true, null);
        response.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed, await response.Content.ReadAsStringAsync());
        (await StepTokenAsync(type, request.Id)).ShouldBe(token);
    }

    [Theory, MemberData(nameof(Workflows))]
    public async Task SelfAndDirectSupervisorCanReadWithoutAdministrativePermissions(ApprovalRequestType type)
    {
        var request = await SubmitAsync(type);
        var requester = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"));
        var own = await ReadAsync<Paging<Resource>>(await requester.GetAsync(Path(type)));
        own.Count.ShouldBe(1);
        own.Data.Single().ApprovalSteps.Count.ShouldBe(2);
        (await ReadAsync<Resource>(await requester.GetAsync($"{Path(type)}/{request.Id}"))).Id.ShouldBe(request.Id);

        // Remove this actor's assignment, making direct supervision the only remaining read access.
        await ExecuteDbContextAsync(async db =>
        {
            var step = await db.RequestApprovalSteps.SingleAsync(s => s.Round.TargetRequestId == request.Id &&
                                                                      s.ApproverEmployeeId == DefaultApproverId);
            db.RequestApprovalSteps.Remove(step);
            var employee = await db.Employees.Include(e => e.Supervisors).SingleAsync(e => e.Id == DefaultEmployeeId);
            if (!employee.Supervisors.Any(s => s.SupervisorId == DefaultApproverId))
                employee.Supervisors.Add(
                    new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultApproverId });
            await db.SaveChangesAsync();
        });
        var reviewer = Reviewer();
        var team = await ReadAsync<Paging<Resource>>(await reviewer.GetAsync(Path(type)));
        team.Count.ShouldBe(1);
        team.Data.Single().CanApprove.ShouldBeFalse();
        team.Data.Single().CanReject.ShouldBeFalse();
        (await ReadAsync<Resource>(await reviewer.GetAsync($"{Path(type)}/{request.Id}"))).Id.ShouldBe(request.Id);
        var mine = await ReadAsync<Paging<Resource>>(await reviewer.GetAsync($"{Path(type)}/me"));
        mine.Count.ShouldBe(0);
    }

    [Theory, MemberData(nameof(Workflows))]
    public async Task AssignedReviewerGetsCapabilitiesAndTimelineBeforeAndAfterPartialVote(ApprovalRequestType type)
    {
        var request = await SubmitAsync(type);
        var token = await StepTokenAsync(type, request.Id);
        var page = await ReadAsync<Paging<Resource>>(
                       await Reviewer().GetAsync($"{Path(type)}?ActionableOnly=true&Filter=CanApprove%3Dtrue"));
        page.Count.ShouldBe(1);
        page.Data.Single().MyApprovalStepConcurrencyToken.ShouldBe(token);
        page.Data.Single().ApprovalSteps.Count.ShouldBe(2);
        (await DecideAsync(type, request.Id, token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var after = await ReadAsync<Resource>(await Reviewer().GetAsync($"{Path(type)}/{request.Id}"));
        after.CanApprove.ShouldBeFalse();
        after.MyApprovalStepStatus.ShouldBe(ApprovalStepStatus.Approved);
        after.ApprovalSteps.Count.ShouldBe(2);
    }

    [Theory, MemberData(nameof(Workflows))]
    public async Task LegacyReviewRoutesAndBatchMetadataAreRemoved(ApprovalRequestType type)
    {
        foreach (var action in new[] { "approve", "reject" })
        {
            var response = await Reviewer().PostAsJsonAsync(
                               $"{Path(type)}/batch/{action}",
                               new { items = Array.Empty<object>() });
            response.StatusCode.ShouldBeOneOf(HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed);
            var legacy = await Reviewer().PostAsJsonAsync($"{Path(type)}/{Guid.NewGuid()}/{action}", new { });
            legacy.StatusCode.ShouldBeOneOf(HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed);

            if (type == ApprovalRequestType.Resignation)
            {
                (await Reviewer().PostAsJsonAsync($"{Path(type)}/{Guid.NewGuid()}/withdrawal/{action}", new { }))
                    .StatusCode.ShouldBeOneOf(HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed);
            }
        }
        (await Reviewer().PostAsJsonAsync($"{Path(type)}/{Guid.NewGuid()}/override", new { }))
            .StatusCode.ShouldBeOneOf(HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed);
        var schemaName = type switch
        {
            ApprovalRequestType.Leave => "LeaveRequests",
            ApprovalRequestType.Wfh => "WfhRequests",
            ApprovalRequestType.AttendanceRegularization => "AttendanceRegularizations",
            ApprovalRequestType.ReimbursementClaim => "ReimbursementClaims",
            _ => "Resignations"
        };
        var metadata = JsonSerializer.Serialize(SchemaRegistry.AllSchemas[schemaName]);
        metadata.ShouldNotContain("MaxApprove");
        metadata.ShouldNotContain("MaxReject");
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task WithdrawalReviewAccepts2000CharacterReason(bool approve)
    {
        var type = ApprovalRequestType.Resignation;
        var request = await SubmitAsync(type);
        (await DecideAsync(type, request.Id, request.Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await DecideAsync(type, request.Id, await StepTokenAsync(type, request.Id, true), true))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        var client = CreateIdempotentClient(await TokenAsync(type, request.Id));
        var reason = new string('w', 2000);
        var pending = await ReadAsync<Resource>(
                          await client.PostAsJsonAsync($"{Path(type)}/me/{request.Id}/withdraw", new { reason }));
        pending.ApprovalSteps.Count.ShouldBe(4);
        var reviewer = Reviewer();
        reviewer.DefaultRequestHeaders.TryAddWithoutValidation("If-Match", $"\"{await TokenAsync(type, request.Id)}\"");
        var (http, review) = await reviewer.ReviewAsync<ResignationResponse>(
                                 this,
                                 type,
                                 approve ? ApprovalDecision.Approve : ApprovalDecision.Reject,
                                 false,
                                 new() { Id = request.Id, Reason = reason });
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        review.ApprovalSteps.Single(step => step.IsCurrent && step.ApproverEmployeeId == DefaultApproverId)
              .Comments.ShouldBe(reason);
        if (!approve)
            review.WithdrawalRejectedReason.ShouldBe(reason);
    }

    [Fact]
    public async Task LegacyPendingInboxRouteIsRemoved()
        => (await Reviewer().GetAsync("/api/v1/approvals/pending")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

    [Fact]
    public async Task TimelyRegularizationRemainsActionableAfterSubmissionWindow()
    {
        var request = await SubmitAsync(ApprovalRequestType.AttendanceRegularization);
        Mock.Get(SeyalAppFixture.TimeProviderDictionary[TestExecutionId]).Setup(clock => clock.GetUtcNow())
            .Returns(new DateTimeOffset(2026, 10, 23, 15, 0, 0, TimeSpan.Zero));
        var detail = await ReadAsync<Resource>(
                         await Reviewer().GetAsync(
                             $"{Path(ApprovalRequestType.AttendanceRegularization)}/{request.Id}"));
        detail.CanApprove.ShouldBeTrue();
        (await DecideAsync(
             ApprovalRequestType.AttendanceRegularization,
             request.Id,
             detail.MyApprovalStepConcurrencyToken!)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private async Task<HttpResponseMessage> ReviewAsync(ApprovalRequestType type,
                                                        Guid id,
                                                        string token,
                                                        bool approve,
                                                        string? reason)
    {
        var client = Reviewer();
        client.DefaultRequestHeaders.TryAddWithoutValidation("If-Match", $"\"{token}\"");

        var result = await client.POSTAsync<CreateApprovalDecisionEndpoint, ApprovalDecisionRequest, EmptyResponse>(
                         new()
                         {
                             ApprovalId = await CurrentApprovalIdAsync(type, id), IfMatch = $"\"{token}\"",
                             Decision = approve ? ApprovalDecision.Approve : ApprovalDecision.Reject, Reason = reason
                         });

        return result.Response;
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());

        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private static string Path(ApprovalRequestType type)
        => "/api/v1/" +
           type switch
           {
               ApprovalRequestType.Leave => "leaves/requests",
               ApprovalRequestType.Wfh => "attendance/wfh/requests",
               ApprovalRequestType.AttendanceRegularization => "attendance/regularizations",
               ApprovalRequestType.ReimbursementClaim => "payroll/reimbursements/claims",
               _ => "resignations"
           };

    public sealed class Resource : ApprovalResponse
    {
        public Guid Id { get; set; }
        public string? RejectedReason { get; set; }
        public string? WithdrawalRejectedReason { get; set; }

        [JsonIgnore]
        public override Guid ApprovalRequestId => Id;
    }
}