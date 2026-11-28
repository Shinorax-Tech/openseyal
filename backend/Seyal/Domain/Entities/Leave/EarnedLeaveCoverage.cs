namespace Seyal.Domain.Entities.Leave;

public enum EarnedLeaveRegime
{
    OrganizationOnly,
    OshCode,
    TamilNaduShops,
    Combined,
    InheritOrganization,
    InheritEstablishment
}

public enum OshAppropriateGovernment
{
    Central,
    State
}

public enum OshWorkerCategory
{
    Standard,
    Adolescent,
    BelowGroundMine
}

public enum StatutoryEarnedLeaveRounding
{
    KeepFractionToTwoDecimals,
    WholeDaysRoundDown,
    WholeDaysRoundUp
}

public enum CombinedEarnedLeaveTreatment
{
    IndependentGrants,
    ReviewedSharedCredits
}

public sealed class EarnedLeaveCoverage : BaseEntity, IOrgScoped
{
    public Branch? Branch { get; set; }
    public Employee? Employee { get; set; }
    public Guid? DesignationId { get; set; }
    public Designation? Designation { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public EarnedLeaveRegime Regime { get; set; }
    public OshAppropriateGovernment? AppropriateGovernment { get; set; }
    public OshWorkerCategory? OshWorkerCategory { get; set; }
    public StatutoryEarnedLeaveRounding? ApprovedOshRounding { get; set; }
    public bool AutoPost { get; set; }
    public CombinedEarnedLeaveTreatment? CombinedTreatment { get; set; }
    public DateOnly? ReviewedTamilNaduServiceStart { get; set; }
    public string? ApprovalReference { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? EmployeeId { get; set; }

    Guid? IOrgScoped.DepartmentId => null;
}