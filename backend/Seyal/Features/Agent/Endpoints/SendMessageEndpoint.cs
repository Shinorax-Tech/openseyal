using FluentValidation;
using Seyal.Data;
using Seyal.Features.Agent.Models;
using Seyal.Features.Agent.Services;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Agent.Endpoints;

public class SendMessageRequest
{
    public Guid SessionId { get; set; }

    [FromHeader(HeaderName = "Idempotency-Key", IsRequired = true)]
    public string IdempotencyKey { get; set; } = string.Empty;

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;
}

public class SendMessageValidator : Validator<SendMessageRequest>
{
    public SendMessageValidator()
    {
        RuleFor(x => x.Message)
            .NotEmpty().WithMessage("Message cannot be empty.")
            .MaximumLength(4000).WithMessage("Message is too long.");
    }
}

public class SendMessageEndpoint(IAgentOrchestratorService orchestratorService,
                                 IAgentStreamIdempotencyService idempotencyService,
                                 IAgentRateLimitService rateLimitService,
                                 AppDbContext dbContext,
                                 ICurrentUserService currentUser)
    : Endpoint<SendMessageRequest>
{
    public override void Configure()
    {
        Post("sessions/{sessionId}/messages");
        Group<AgentGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(SendMessageRequest req, CancellationToken ct)
    {
        var idempotency = await idempotencyService.TryBeginAsync(
                              currentUser.OrganizationId!.Value,
                              currentUser.EmployeeId!.Value,
                              req.SessionId,
                              req.IdempotencyKey,
                              ct);

        if (idempotency == AgentStreamIdempotencyStatus.Processing)
        {
            await Send.ResponseAsync(
                new { error = "A request with this Idempotency-Key is already processing." },
                StatusCodes.Status409Conflict,
                ct);

            return;
        }

        if (idempotency == AgentStreamIdempotencyStatus.Completed)
        {
            await Send.EventStreamAsync("message_chunk", EmptyStreamAsync(), ct);

            return;
        }

        var limitResult = await rateLimitService.CheckAndRecordUsageAsync(
                              currentUser.OrganizationId!.Value,
                              currentUser.EmployeeId!.Value,
                              ct);

        if (!limitResult.IsAllowed)
        {
            await idempotencyService.MarkFailedAsync(
                currentUser.OrganizationId.Value,
                currentUser.EmployeeId.Value,
                req.SessionId,
                req.IdempotencyKey);

            throw new ApiException(StatusCodes.Status402PaymentRequired, limitResult.Reason);
        }

        var session = await dbContext.AgentSessions
                                     .AsNoTracking()
                                     .FirstOrDefaultAsync(
                                         s => s.Id == req.SessionId && s.EmployeeId == currentUser.EmployeeId!.Value,
                                         ct);

        if (session == null)
        {
            await idempotencyService.MarkFailedAsync(
                currentUser.OrganizationId.Value,
                currentUser.EmployeeId.Value,
                req.SessionId,
                req.IdempotencyKey);
            await Send.NotFoundAsync(ct);

            return;
        }

        if (!ConcurrencyTokenHelper.TryParseHeader(req.IfMatch, out var expectedXmin) ||
            session.xmin != expectedXmin)
        {
            await idempotencyService.MarkFailedAsync(
                currentUser.OrganizationId.Value,
                currentUser.EmployeeId.Value,
                req.SessionId,
                req.IdempotencyKey);
            await Send.ResponseAsync(
                new { error = "The session changed. Refresh it before sending another message." },
                StatusCodes.Status412PreconditionFailed,
                ct);

            return;
        }

        try
        {
            await Send.EventStreamAsync(
                "message_chunk",
                orchestratorService.ProcessMessageStreamAsync(req.SessionId, req.Message, req.IfMatch, ct),
                ct);

            await idempotencyService.MarkCompletedAsync(
                currentUser.OrganizationId!.Value,
                currentUser.EmployeeId!.Value,
                req.SessionId,
                req.IdempotencyKey);
        }
        catch
        {
            await idempotencyService.MarkFailedAsync(
                currentUser.OrganizationId!.Value,
                currentUser.EmployeeId!.Value,
                req.SessionId,
                req.IdempotencyKey);

            throw;
        }
    }

    private static async IAsyncEnumerable<AgentStreamChunk> EmptyStreamAsync()
    {
        await Task.CompletedTask;

        yield break;
    }
}