namespace Seyal.Domain.Common;

public interface ICanSoftDelete
{
    DateTime? DeletedAt { get; set; }
}