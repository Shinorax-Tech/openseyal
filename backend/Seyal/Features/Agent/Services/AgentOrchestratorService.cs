using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.Extensions.Options;
using OpenAI.Chat;
using Seyal.Data;
using Seyal.Domain.Entities.Agent;
using Seyal.Features.Agent.Models;
using Seyal.Features.Agent.Tools;
using Seyal.Features.Common;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Agent.Services;

public interface IAgentOrchestratorService
{
    IAsyncEnumerable<AgentStreamChunk> ProcessMessageStreamAsync(Guid sessionId,
                                                                 string userMessage,
                                                                 string ifMatch,
                                                                 CancellationToken ct = default);
}

public class AgentOrchestratorService(AppDbContext dbContext,
                                      IAgentChatClientFactory chatClientFactory,
                                      IEnumerable<IAgentTool> availableTools,
                                      IAiConfigurationService aiConfigService,
                                      IPermissionCacheService permissionCache,
                                      ICurrentUserService currentUser,
                                      ITimezoneService tzService,
                                      TimeProvider timeProvider,
                                      ILogger<AgentOrchestratorService> logger,
                                      IOptions<AgentOrchestratorOptions> options) : IAgentOrchestratorService
{
    public async IAsyncEnumerable<AgentStreamChunk> ProcessMessageStreamAsync(Guid sessionId,
                                                                              string userMessage,
                                                                              string ifMatch,
                                                                              [EnumeratorCancellation]
                                                                              CancellationToken ct = default)
    {
        var organizationId = currentUser.OrganizationId!.Value;
        var employeeId = currentUser.EmployeeId!.Value;

        var session = await dbContext.AgentSessions
                                     .Include(s => s.Employee).ThenInclude(e => e.User)
                                     .Include(s => s.Employee).ThenInclude(e => e.Branch)
                                     .FirstOrDefaultAsync(s => s.Id == sessionId && s.EmployeeId == employeeId, ct);

        if (session == null)
        {
            yield return Error("Session not found.");

            yield break;
        }

        if (!ConcurrencyTokenHelper.TryParseHeader(ifMatch, out var expectedXmin) || session.xmin != expectedXmin)
        {
            yield return Error("The session changed. Refresh the session and retry your message.");

            yield break;
        }

        var aiConfig = await aiConfigService.GetConfigurationAsync(ct);
        var chatClient = chatClientFactory.Create(aiConfig.ModelName);
        var permissions = await permissionCache.GetUserPermissionsAsync(organizationId, currentUser.UserId!.Value, ct);
        var authorizedTools = availableTools
                              .Where(t => t.RequiredPermissions.Length == 0 ||
                                          t.RequiredPermissions.All(permissions.Contains))
                              .ToList();

        var chatOptions = new ChatCompletionOptions();
        var toolMap = new Dictionary<string, IAgentTool>();

        foreach (var tool in authorizedTools)
        {
            chatOptions.Tools.Add(tool.GetToolDefinition());
            toolMap[tool.Name] = tool;
        }

        var messages = await BuildMessagesAsync(session, aiConfig.SystemPrompt, userMessage, organizationId, ct);
        session.Messages.Add(
            new()
            {
                Role = "user",
                Content = userMessage,
                CreatedAt = timeProvider.GetUtcNow().UtcDateTime
            });
        session.MessageCount++;

        var initialSaveError = await TrySaveAsync(session, ct);

        if (initialSaveError != null)
        {
            yield return Error("Failed to save your message. Please try again.");

            yield break;
        }

        Exception? processingError = null;
        var timeoutOccurred = false;
        var iterationLimitReached = false;
        var iteration = 0;
        var requiresAction = true;

        while (requiresAction && processingError == null)
        {
            iteration++;

            if (iteration > options.Value.MaxToolIterations)
            {
                iterationLimitReached = true;

                break;
            }

            requiresAction = false;
            var assistantContent = new StringBuilder();
            var toolCallBuffer = new Dictionary<int, AccumulatedToolCall>();
            using var modelTimeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            modelTimeoutCts.CancelAfter(options.Value.ModelTimeout);
            var updates = chatClient.CompleteChatStreamingAsync(messages, chatOptions, modelTimeoutCts.Token)
                                    .GetAsyncEnumerator(modelTimeoutCts.Token);

            while (true)
            {
                bool hasUpdate;

                try
                {
                    hasUpdate = await updates.MoveNextAsync();
                }
                catch (OperationCanceledException ex) when (modelTimeoutCts.IsCancellationRequested &&
                                                            !ct.IsCancellationRequested)
                {
                    timeoutOccurred = true;
                    processingError = ex;

                    break;
                }
                catch (Exception ex)
                {
                    processingError = ex;

                    break;
                }

                if (!hasUpdate)
                    break;

                var update = updates.Current;
                if (update.Usage is { } usage)
                    session.TotalTokens += usage.TotalTokenCount;

                foreach (var contentUpdate in update.ContentUpdate)
                {
                    assistantContent.Append(contentUpdate.Text);

                    yield return new() { Content = contentUpdate.Text };
                }

                foreach (var toolUpdate in update.ToolCallUpdates)
                {
                    if (!toolCallBuffer.TryGetValue(toolUpdate.Index, out var call))
                    {
                        call = new();
                        toolCallBuffer[toolUpdate.Index] = call;
                    }

                    if (toolUpdate.ToolCallId != null)
                        call.Id = toolUpdate.ToolCallId;
                    if (toolUpdate.FunctionName != null)
                        call.Name = toolUpdate.FunctionName;
                    if (toolUpdate.FunctionArgumentsUpdate != null)
                        call.Arguments.Append(toolUpdate.FunctionArgumentsUpdate);
                }
            }

            await updates.DisposeAsync();

            if (processingError != null)
                break;

            var finalContent = assistantContent.ToString();
            var assistantMessage = new AgentMessageRecord
            {
                Role = "assistant",
                Content = string.IsNullOrEmpty(finalContent) ? null : finalContent,
                CreatedAt = timeProvider.GetUtcNow().UtcDateTime
            };

            if (toolCallBuffer.Count == 0)
            {
                messages.Add(new AssistantChatMessage(finalContent));
                session.Messages.Add(assistantMessage);
                processingError = await TrySaveAsync(session, ct);

                continue;
            }

            var sdkToolCalls = new List<ChatToolCall>();

            foreach (var call in toolCallBuffer.Values)
            {
                var args = call.Arguments.ToString();
                assistantMessage.ToolCalls.Add(
                    new()
                    {
                        Id = call.Id,
                        FunctionName = call.Name,
                        FunctionArguments = args
                    });
                sdkToolCalls.Add(
                    ChatToolCall.CreateFunctionToolCall(
                        call.Id,
                        call.Name,
                        BinaryData.FromString(args)));
            }

            messages.Add(new AssistantChatMessage(sdkToolCalls));
            session.Messages.Add(assistantMessage);
            processingError = await TrySaveAsync(session, ct);

            if (processingError != null)
                break;

            foreach (var call in toolCallBuffer.Values)
            {
                var toolMessage = await ExecuteToolAsync(call, toolMap, organizationId, employeeId, sessionId, ct);

                if (toolMessage.IsWidget)
                    yield return new() { WidgetName = call.Name, WidgetData = toolMessage.WidgetData };

                messages.Add(new ToolChatMessage(call.Id, toolMessage.LlmMessage));
                session.Messages.Add(
                    new()
                    {
                        Role = "tool",
                        ToolCallId = call.Id,
                        Content = toolMessage.LlmMessage,
                        CreatedAt = timeProvider.GetUtcNow().UtcDateTime
                    });
            }

            processingError = await TrySaveAsync(session, ct);
            requiresAction = processingError == null;
        }

        if (iterationLimitReached)
        {
            const string limitMessage = "Agent operational limit reached after the maximum number of tool iterations.";
            session.Messages.Add(
                new()
                {
                    Role = "system",
                    Content = limitMessage,
                    CreatedAt = timeProvider.GetUtcNow().UtcDateTime
                });
            await TrySaveAsync(session, CancellationToken.None);

            yield return Error(limitMessage);

            yield break;
        }

        if (processingError == null)
            yield break;

        logger.LogError(processingError, "Agent processing failed for session {SessionId}", sessionId);
        var errorMessage =
            timeoutOccurred ? "Error: LLM Gateway Timeout" : "Agent processing failed. Please try again.";
        session.Messages.Add(
            new()
            {
                Role = "system",
                Content = errorMessage,
                CreatedAt = timeProvider.GetUtcNow().UtcDateTime
            });
        await TrySaveAsync(session, CancellationToken.None);

        yield return Error(errorMessage);
    }

    private async Task<List<ChatMessage>> BuildMessagesAsync(AgentSession session,
                                                             string systemPrompt,
                                                             string userMessage,
                                                             Guid organizationId,
                                                             CancellationToken ct)
    {
        var messages = new List<ChatMessage> { new SystemChatMessage(systemPrompt) };
        var tzInfo = await tzService.GetEffectiveTimezoneAsync(organizationId, session.Employee.BranchId, ct);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(timeProvider.GetUtcNow().UtcDateTime, tzInfo);
        messages.Add(
            new SystemChatMessage(
                $"""
                 [User Context]
                 Name: {session.Employee.User.FirstName} {session.Employee.User.LastName}
                 Today's Date: {localNow:yyyy-MM-dd} ({localNow.DayOfWeek})
                 """));

        foreach (var dbMessage in session.Messages)
        {
            switch (dbMessage.Role)
            {
                case "user":
                    messages.Add(new UserChatMessage(dbMessage.Content));

                    break;
                case "assistant":
                    if (dbMessage.ToolCalls.Count != 0)
                    {
                        var calls = dbMessage.ToolCalls.Select(call =>
                            ChatToolCall.CreateFunctionToolCall(
                                call.Id,
                                call.FunctionName,
                                BinaryData.FromString(call.FunctionArguments)));
                        messages.Add(new AssistantChatMessage(calls));
                    }
                    else
                        messages.Add(new AssistantChatMessage(dbMessage.Content));

                    break;
                case "tool":
                    messages.Add(new ToolChatMessage(dbMessage.ToolCallId, dbMessage.Content));

                    break;
            }
        }

        messages.Add(new UserChatMessage(userMessage));

        return messages;
    }

    private async Task<AgentToolResult> ExecuteToolAsync(AccumulatedToolCall call,
                                                         IReadOnlyDictionary<string, IAgentTool> toolMap,
                                                         Guid organizationId,
                                                         Guid employeeId,
                                                         Guid sessionId,
                                                         CancellationToken ct)
    {
        if (!toolMap.TryGetValue(call.Name, out var tool))
            return AgentToolResult.Text("Error: Tool not found or you lack permission to use it.");

        try
        {
            return await tool.ExecuteAsync(call.Arguments.ToString(), organizationId, employeeId, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Agent tool {ToolName} failed for session {SessionId}", call.Name, sessionId);

            return AgentToolResult.Text("Error executing tool. Please explain the issue to the user.");
        }
    }

    private async Task<Exception?> TrySaveAsync(AgentSession session, CancellationToken ct)
    {
        try
        {
            await dbContext.SaveChangesAsync(ct);

            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    private static AgentStreamChunk Error(string message)
        => new() { Content = $"[System Error]: {message}", IsError = true };

    private sealed class AccumulatedToolCall
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public StringBuilder Arguments { get; } = new();
    }
}