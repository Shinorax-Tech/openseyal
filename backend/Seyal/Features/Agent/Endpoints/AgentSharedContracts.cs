using Seyal.Domain.Entities.Agent;

namespace Seyal.Features.Agent.Endpoints;

public class AgentSessionResponse
{
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public int TotalTokens { get; set; }
    public int MessageCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public string ConcurrencyToken { get; set; } = string.Empty;
}

public class AgentSessionDetailResponse : AgentSessionResponse
{
    public List<AgentMessageRecord> Messages { get; set; } = [];
}