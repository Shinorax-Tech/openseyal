using System.ComponentModel.DataAnnotations.Schema;

namespace Seyal.Domain.Entities.Agent;

public class AgentSession : BaseEntity, ICanSoftDelete
{
    public Guid EmployeeId { get; set; }
    public string Title { get; set; } = "New Chat";

    public int TotalTokens { get; set; }
    public int MessageCount { get; set; }

    [Column(TypeName = "jsonb")]
    public List<AgentMessageRecord> Messages { get; set; } = [];

    public Organization Organization { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
    public Guid OrganizationId { get; set; }

    public DateTime? DeletedAt { get; set; }
}