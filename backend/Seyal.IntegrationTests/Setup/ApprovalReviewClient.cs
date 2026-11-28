using System.Text.Json;
using System.Text.Json.Serialization;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Data;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Services.Approvals;
using Seyal.Features.Approvals;

namespace Seyal.IntegrationTests.Setup;

public abstract partial class SeyalTestBase
{
    protected static async Task SeedCompletedApprovalAsync(AppDbContext db, IApprovalRequest request, bool approved)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var round = await new ApprovalExecutionEngine(db).MaterializeAsync(request, default);
        round.Status = approved ? ApprovalRoundStatus.Approved : ApprovalRoundStatus.Rejected;
        round.CompletedAt = db.Clock.GetUtcNow().UtcDateTime;
        var first = true;

        foreach (var step in round.Steps)
        {
            step.Status = approved ? ApprovalStepStatus.Approved :
                          first ? ApprovalStepStatus.Rejected : ApprovalStepStatus.Cancelled;
            step.DecisionAt = round.CompletedAt;
            if (step.Status != ApprovalStepStatus.Cancelled)
                step.DecisionActorEmployeeId = step.ApproverEmployeeId;
            first = false;
        }
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public Task<Guid> CurrentApprovalIdAsync(ApprovalRequestType type, Guid requestId)
        => ExecuteDbContextAsync(async db => await db.ApprovalRounds.AsNoTracking()
                                                     .Where(r => r.RequestType == type &&
                                                                 r.TargetRequestId == requestId &&
                                                                 r.IsCurrent)
                                                     .Select(r => (Guid?)r.Id).SingleOrDefaultAsync() ??
                                             requestId);
}

// Domain regression tests supply parent IDs and inspect the typed evidence returned by the common API.
// Transport-specific tests use ApprovalDecisionRequest/ApprovalDetailResponse directly.
public sealed class ApprovalReviewInput
{
    public Guid Id { get; set; }
    public string? IfMatch { get; set; }
    public string? Reason { get; set; }
    public decimal? ApprovedAmount { get; set; }
    public DateOnly? ApprovedLastWorkingDay { get; set; }
    public bool? WaiveNoticeShortfall { get; set; }
    public bool Approve { get; set; }
}

public static class ApprovalReviewClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task<(HttpResponseMessage Response, TResponse Result)> ReviewAsync<TResponse>(
        this HttpClient client,
        SeyalTestBase fixture,
        ApprovalRequestType type,
        ApprovalDecision decision,
        bool overrideDecision,
        ApprovalReviewInput input)
    {
        var request = new ApprovalDecisionRequest
        {
            ApprovalId = await fixture.CurrentApprovalIdAsync(type, input.Id),
            IfMatch = input.IfMatch ??
                      (client.DefaultRequestHeaders.TryGetValues("If-Match", out var values)
                           ? values.First()
                           : ""),
            Decision = overrideDecision ? input.Approve ? ApprovalDecision.Approve : ApprovalDecision.Reject : decision,
            Reason = input.Reason,
            Terms = new()
            {
                ApprovedAmount = input.ApprovedAmount, ApprovedLastWorkingDay = input.ApprovedLastWorkingDay,
                WaiveNoticeShortfall = input.WaiveNoticeShortfall
            }
        };
        if (!string.IsNullOrEmpty(request.IfMatch) && !request.IfMatch.StartsWith('"'))
            request.IfMatch = $"\"{request.IfMatch}\"";
        var (http, detail) = overrideDecision
                                 ? await client
                                       .POSTAsync<CreateApprovalOverrideEndpoint, ApprovalDecisionRequest,
                                           ApprovalDetailResponse>(request)
                                 : await client
                                       .POSTAsync<CreateApprovalDecisionEndpoint, ApprovalDecisionRequest,
                                           ApprovalDetailResponse>(request);

        if (typeof(TResponse) == typeof(EmptyResponse))
            return (http, default!);
        if (!http.IsSuccessStatusCode)
            return (http, (await http.Content.ReadFromJsonAsync<TResponse>(Json))!);
        if (typeof(TResponse) == typeof(ApprovalDetailResponse))
            return (http, (TResponse)(object)detail);

        var evidence = detail.Evidence switch
        {
            LeaveApprovalEvidence e => (ApprovalResponse)e.Request,
            WfhApprovalEvidence e => e.Request,
            RegularizationApprovalEvidence e => e.Request,
            ReimbursementApprovalEvidence e => e.Request,
            ResignationApprovalEvidence e => e.Request,
            _ => throw new InvalidOperationException("Missing approval evidence.")
        };

        return (http,
                JsonSerializer.SerializeToElement(evidence, evidence.GetType(), Json).Deserialize<TResponse>(Json)!);
    }
}