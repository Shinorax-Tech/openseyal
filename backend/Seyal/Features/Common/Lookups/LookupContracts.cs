using FluentValidation;

namespace Seyal.Features.Common.Lookups;

/// <summary>
/// Operation being rendered. Filter contexts use visible records' captured ownership;
/// target contexts use the operation's permission and effective employee assignment.
/// </summary>
public enum LookupContext
{
    TimesheetFilter = 1,
    SessionFilter,
    RegularizationFilter,
    LeaveRequestFilter,
    WfhRequestFilter,
    ResignationFilter,
    ReimbursementClaimFilter,
    PayslipFilter,
    EmployeeFilter,
    EmployeeTarget,
    OnboardingTarget,
    SessionTarget,
    LeaveBalanceTarget,
    PayDeductionTarget,
    PayrollAdjustmentTarget,
    SalaryRevisionTarget,
    ProductivityFilter,
    SalaryFilter,
    SalaryRevisionFilter,
    PayDeductionFilter,
    PayrollAdjustmentFilter,
    TaxDeclarationFilter,
    FbpDeclarationFilter,
    LeaveBalanceFilter,
    LeaveTransactionFilter,
    WfhBalanceFilter,
    AttendancePolicyTarget,
    LeavePolicyTarget,
    WfhPolicyTarget,
    PayrollRunTarget,
    TimesheetTarget,
    DepartmentFilter,
    DepartmentTarget,
    DesignationFilter,
    DesignationTarget,
    ApprovalConfigurationFilter,
    ApprovalConfigurationTarget,
    RoleAssignmentTarget,
    TeamMonitorFilter,
    AttendancePolicyFilter,
    ShiftFilter,
    WorkWeekProfileFilter,
    PublicHolidayFilter,
    LeavePolicyFilter,
    WfhPolicyFilter,
    InvitationFilter,
    CandidateFilter,
    PublicHolidayTarget,
    ResignationPolicyTarget,
    ResignationPolicyFilter,
    FileFilter,
    AuditLogFilter
}

public sealed class LookupRequest
{
    [QueryParam]
    public LookupContext Context { get; set; }

    [QueryParam]
    public string? Search { get; set; }

    [QueryParam]
    public int Page { get; set; } = 1;

    [QueryParam]
    public int PageSize { get; set; } = 20;

    [QueryParam]
    public Guid? BranchId { get; set; }

    [QueryParam]
    public Guid? DepartmentId { get; set; }

    [QueryParam]
    public DateOnly? Date { get; set; }
}

public sealed class LookupValidator : Validator<LookupRequest>
{
    public LookupValidator()
    {
        RuleFor(r => r.Context).IsInEnum();
        RuleFor(r => r.Page).InclusiveBetween(1, 1000000);
        RuleFor(r => r.PageSize).InclusiveBetween(1, 100);
        RuleFor(r => r.Date).NotNull().When(r => r.Context is LookupContext.SessionTarget or
                                                              LookupContext.PayDeductionTarget or
                                                              LookupContext.PayrollAdjustmentTarget or
                                                              LookupContext.SalaryRevisionTarget);
        RuleFor(r => r.Search).MaximumLength(200);
        RuleFor(r => r.BranchId).NotEqual(Guid.Empty);
        RuleFor(r => r.DepartmentId).NotEqual(Guid.Empty);
    }
}

public sealed class LookupOption
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
}