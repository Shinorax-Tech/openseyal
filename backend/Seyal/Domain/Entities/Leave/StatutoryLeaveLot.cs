namespace Seyal.Domain.Entities.Leave;

public sealed class StatutoryLeaveLot : BaseEntity
{
    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public Guid CoverageId { get; set; }
    public EarnedLeaveCoverage Coverage { get; set; } = null!;
    public EarnedLeaveRegime? SourceRegime { get; set; }
    public DateOnly? SharedTamilNaduPeriodStart { get; set; }
    public decimal SharedTamilNaduCreditedDays { get; set; }
    public Guid? SharedFromLotId { get; set; }
    public StatutoryLeaveLot? SharedFromLot { get; set; }
    public decimal SharedTransferredDays { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly AvailableFrom { get; set; }
    public DateOnly AssessmentThrough { get; set; }
    public string ReviewReference { get; set; } = string.Empty;
    public Guid? ReviewedByUserId { get; set; }
    public string CalculationJson { get; set; } = "{}";
    public decimal GrantedDays { get; set; }
    public ICollection<StatutoryLeaveCorrection> Corrections { get; set; } = [];
    public decimal WithheldAtAccumulationLimit { get; set; }
    public decimal RemainingDays { get; set; }
    public decimal ReservedDays { get; set; }
    public decimal PayableDays { get; set; }
    public decimal PayableReservedDays { get; set; }
    public bool ProtectedRefusal { get; set; }
    public Guid? RefusedRequestId { get; set; }
    public Guid OrganizationId { get; set; }
}

public enum StatutoryLeaveAllocationState
{
    Reserved,
    Consumed,
    Released,
    Reversed
}

public sealed class StatutoryLeaveAllocation : BaseEntity
{
    public Guid LotId { get; set; }
    public StatutoryLeaveLot Lot { get; set; } = null!;
    public Guid RequestId { get; set; }
    public LeaveRequest Request { get; set; } = null!;
    public DateOnly Date { get; set; }
    public decimal Days { get; set; }
    public decimal PayableOnReleaseDays { get; set; }
    public StatutoryLeaveAllocationState State { get; set; }
    public Guid OrganizationId { get; set; }
}