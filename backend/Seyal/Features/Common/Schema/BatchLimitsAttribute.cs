namespace Seyal.Features.Common.Schema;

[AttributeUsage(AttributeTargets.Class)]
public class BatchLimitsAttribute(int maxItems) : Attribute
{
    public int MaxItems { get; } = maxItems;
}