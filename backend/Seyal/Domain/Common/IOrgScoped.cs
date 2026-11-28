namespace Seyal.Domain.Common;

/// <summary>A resource tied to an organizational scope.</summary>
public interface IOrgScoped
{
    Guid? BranchId { get; }
    Guid? DepartmentId => null;
    Guid? EmployeeId => null;
}

/// <summary>Immutable historical ownership captured from dated employee assignments.</summary>
public interface IHistoricalOrgStamped : IOrgScoped
{
    Guid OrganizationId { get; set; }
    new Guid BranchId { get; set; }
    string BranchName { get; set; }
    new Guid? DepartmentId { get; set; }
    string? DepartmentName { get; set; }
    new Guid EmployeeId { get; set; }

    Guid? IOrgScoped.BranchId => BranchId;
    Guid? IOrgScoped.DepartmentId => DepartmentId;
    Guid? IOrgScoped.EmployeeId => EmployeeId;
}