using OpenAI;
using OpenAI.Chat;

namespace Seyal.Features.Agent.Services;

public sealed class AgentOrchestratorOptions
{
    public int MaxToolIterations { get; set; } = 5;
    public TimeSpan ModelTimeout { get; set; } = TimeSpan.FromSeconds(60);
}

public sealed class AgentRateLimitOptions
{
    public long MaxOrganizationMessagesPerMonth { get; set; } = 5000;
    public long MaxEmployeeMessagesPerDay { get; set; } = 100;
    public int OrganizationKeyTtlSeconds { get; set; } = (int)TimeSpan.FromDays(32).TotalSeconds;
    public int EmployeeKeyTtlSeconds { get; set; } = (int)TimeSpan.FromDays(2).TotalSeconds;
}

public interface IAgentChatClientFactory
{
    IAgentChatClient Create(string modelName);
}

public interface IAgentChatClient
{
    IAsyncEnumerable<StreamingChatCompletionUpdate> CompleteChatStreamingAsync(IEnumerable<ChatMessage> messages,
                                                                               ChatCompletionOptions options,
                                                                               CancellationToken cancellationToken);
}

public sealed class OpenAiAgentChatClientFactory(OpenAIClient client) : IAgentChatClientFactory
{
    public IAgentChatClient Create(string modelName)
        => new OpenAiAgentChatClient(client.GetChatClient(modelName));
}

public sealed class OpenAiAgentChatClient(ChatClient client) : IAgentChatClient
{
    public IAsyncEnumerable<StreamingChatCompletionUpdate> CompleteChatStreamingAsync(IEnumerable<ChatMessage> messages,
        ChatCompletionOptions options,
        CancellationToken cancellationToken)
        => client.CompleteChatStreamingAsync(messages, options, cancellationToken);
}