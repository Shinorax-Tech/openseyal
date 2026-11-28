using System.ComponentModel.DataAnnotations;

namespace Seyal.Domain.Common;

public abstract class BaseEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    // ReSharper disable once InconsistentNaming
    [Timestamp]
    public uint xmin { get; set; }
}