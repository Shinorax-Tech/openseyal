namespace Seyal.Domain.Entities;

public class SystemAiConfiguration : BaseEntity
{
    public string SystemPrompt { get; set; } = string.Empty;
    public string ModelName { get; set; } = string.Empty;
}