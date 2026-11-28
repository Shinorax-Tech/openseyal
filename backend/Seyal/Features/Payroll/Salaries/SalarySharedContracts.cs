using System.Linq.Expressions;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;

namespace Seyal.Features.Payroll.Salaries;

public class SalaryEarningDto
{
    public DateTime? DeletedAt { get; set; }
    public Guid EarningComponentId { get; set; }
    public string EarningComponentName { get; set; } = string.Empty;
    public ComponentValueType CalculationType { get; set; }
    public decimal Value { get; set; }
}

public class SalaryDeductionDto
{
    public DateTime? DeletedAt { get; set; }
    public Guid DeductionComponentId { get; set; }
    public string DeductionComponentName { get; set; } = string.Empty;
    public decimal Value { get; set; }
}

[ApiResource("Salaries", Operations = ApiOps.Read)]
public class SalaryResponse
{
    public CurrencyCode Currency { get; set; } = CurrencyCode.XXX;
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string? EmployeeCode { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string? DepartmentName { get; set; }
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public Guid? DepartmentId { get; set; }

    public Guid? PreviousSalaryId { get; set; }
    public DateOnly EffectiveFrom { get; set; }

    [ApiField(Label = "Effective To")]
    public DateOnly? EffectiveTo { get; set; }

    public decimal AnnualCtc { get; set; }

    public List<SalaryEarningDto> Earnings { get; set; } = [];
    public List<SalaryDeductionDto> Deductions { get; set; } = [];

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;

    public static Expression<Func<Salary, SalaryResponse>> Projection(IQueryable<Branch> branches,
                                                                      bool includeDetails = true)
        => e => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            EmployeeId = e.EmployeeId,
            EmployeeCode = e.Employee.EmployeeCode,
            EmployeeName = e.Employee.User.FirstName + " " + e.Employee.User.LastName,
            DepartmentName = e.DepartmentName,
            DepartmentId = e.DepartmentId,
            BranchId = e.BranchId,
            Currency = branches.Where(b => b.Id == e.BranchId).Select(b => b.Currency).FirstOrDefault() ??
                       CurrencyCode.XXX,
            BranchName = e.BranchName,
            PreviousSalaryId = e.PreviousSalaryId,
            EffectiveFrom = e.EffectiveFrom,
            EffectiveTo = e.EffectiveTo,
            AnnualCtc = e.AnnualCtc,
            Earnings = includeDetails
                           ? e.Earnings.Select(se => new SalaryEarningDto
                           {
                               DeletedAt = se.DeletedAt,
                               EarningComponentId = se.EarningComponentId,
                               EarningComponentName = se.EarningComponent.DisplayName,
                               CalculationType = se.CalculationType,
                               Value = se.Value
                           }).ToList()
                           : new(),
            Deductions = includeDetails
                             ? e.Deductions.Select(d => new SalaryDeductionDto
                             {
                                 DeletedAt = d.DeletedAt,
                                 DeductionComponentId = d.DeductionComponentId,
                                 DeductionComponentName = d.DeductionComponent.DeductionName,
                                 Value = d.Value
                             }).ToList()
                             : new(),
            ConcurrencyToken = e.xmin.ToString()
        };
}