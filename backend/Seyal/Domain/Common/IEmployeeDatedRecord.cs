namespace Seyal.Domain.Common;

/// <summary>Employee business history that constrains correction of the employment start date.</summary>
public interface IEmployeeDatedRecord
{
    Guid EmployeeId { get; }
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class EmployeeHistoryDateAttribute : Attribute;