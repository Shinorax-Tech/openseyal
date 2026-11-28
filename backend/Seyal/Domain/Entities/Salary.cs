using Seyal.Domain.Entities.Payroll;

namespace Seyal.Domain.Entities;

public class Salary : BaseEntity, ICanSoftDelete, IHistoricalOrgStamped, IEmployeeDatedRecord
{
    public Guid? PreviousSalaryId { get; set; }
    public Salary? PreviousSalary { get; set; }

    [EmployeeHistoryDate]
    public DateOnly EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }
    public decimal AnnualCtc { get; set; }

    public Organization Organization { get; set; } = null!;
    public Employee Employee { get; set; } = null!;

    public ICollection<SalaryEarning> Earnings { get; set; } = [];
    public ICollection<SalaryDeduction> Deductions { get; set; } = [];
    public ICollection<PaySlip> PaySlips { get; set; } = [];
    public DateTime? DeletedAt { get; set; }
    public string? DepartmentName { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public Guid OrganizationId { get; set; }
}