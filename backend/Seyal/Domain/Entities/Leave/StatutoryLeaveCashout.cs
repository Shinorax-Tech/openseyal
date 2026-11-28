namespace Seyal.Domain.Entities.Leave;

public enum StatutoryLeaveCashoutKind
{
    YearEndExcess,
    YearEndOnDemand,
    Separation
}

public enum StatutoryLeaveCashoutState
{
    Approved,
    Attached,
    Consumed,
    Released
}

public sealed class StatutoryLeaveCashout : BaseEntity, IOrgScoped
{
    public Guid BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public Guid CoverageId { get; set; }
    public EarnedLeaveCoverage Coverage { get; set; } = null!;
    public EarnedLeaveRegime? SourceRegime { get; set; }
    public Guid? PaySlipId { get; set; }
    public PaySlip? PaySlip { get; set; }
    public Guid ApprovedByUserId { get; set; }
    public StatutoryLeaveCashoutKind Kind { get; set; }
    public StatutoryLeaveCashoutState State { get; set; }
    public DateOnly AsOf { get; set; }
    public decimal Days { get; set; }
    public decimal UnpostedSeparationDays { get; set; }
    public decimal DailyWage { get; set; }
    public decimal PayoutAmount { get; set; }
    public decimal TaxableAmount { get; set; }
    public string WageEvidence { get; set; } = string.Empty;
    public string ReviewReference { get; set; } = string.Empty;
    public ICollection<StatutoryLeaveCashoutAllocation> Allocations { get; set; } = [];
    public Guid OrganizationId { get; set; }
    public Guid? DepartmentId { get; set; }

    Guid? IOrgScoped.BranchId => BranchId;
    Guid? IOrgScoped.EmployeeId => EmployeeId;
}

public sealed class StatutoryLeaveCashoutAllocation : BaseEntity
{
    public Guid CashoutId { get; set; }
    public StatutoryLeaveCashout Cashout { get; set; } = null!;
    public Guid LotId { get; set; }
    public StatutoryLeaveLot Lot { get; set; } = null!;
    public decimal UsableDays { get; set; }
    public decimal ExcessPayableDays { get; set; }
    public Guid OrganizationId { get; set; }
}