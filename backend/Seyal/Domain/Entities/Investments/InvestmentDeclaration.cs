using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Investments;

public class InvestmentDeclaration : BaseEntity, ICanSoftDelete, IHistoricalOrgStamped
{
    public const int MaxReturnReasonLength = 2000;

    public string? ReturnReason { get; set; }
    public TaxRegime TaxRegime { get; set; } = TaxRegime.India_New_2026;
    public FiscalPeriod FiscalPeriod { get; set; } = new();
    public InvestmentDeclarationStatus Status { get; set; } = InvestmentDeclarationStatus.Pending;
    public DateTime SubmittedOn { get; set; }
    public Guid? ReviewedById { get; set; }

    public ICollection<InvestmentDeclarationItem> Items { get; set; } = [];

    public Organization Organization { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
    public Employee? ReviewedBy { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? DepartmentName { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public Guid OrganizationId { get; set; }
}