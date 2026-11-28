namespace Seyal.Features.LeaveManagement.LeavePolicies;

/// <summary>Reviewed entries for the Form XX worker page.</summary>
public sealed record OshLeaveRegisterRow
{
    public string? SicknessOrAccidents { get; init; }
    public string? AuthorisedLeave { get; init; }
    public string? LockoutOrLegalStrike { get; init; }
    public string? InvoluntaryUnemployment { get; init; }
    public string? OtherInterruptions { get; init; }
    public DateOnly? LeaveDueFrom { get; init; }
    public bool LeaveNotDesiredNext12Months { get; init; }
    public DateOnly? LeaveAllowedFrom { get; init; }
    public string? AdvanceWages { get; init; }
    public DateOnly? DischargedOn { get; init; }
    public DateOnly? PaidInLieuOn { get; init; }
    public decimal? AmountPaidInLieu { get; init; }
    public decimal AccumulatedCarryForwardDays { get; init; }
    public string? Remarks { get; init; }
}

/// <summary>Identifies the worker, year and optional establishment for a register read.</summary>
public sealed record GetOshLeaveRegisterRequest
{
    public Guid EmployeeId { get; init; }
    public int Year { get; init; }

    [QueryParam]
    public Guid? BranchId { get; init; }
}

/// <summary>Reviewed statutory register page and the version token for a correction.</summary>
public sealed record OshLeaveRegisterResponse(Guid Id,
                                              int Revision,
                                              string ConcurrencyToken,
                                              DateOnly EnteredService,
                                              string Establishment,
                                              string WorkerName,
                                              string? Department,
                                              string WorkerRegisterNumber,
                                              string FatherName,
                                              bool Adolescent,
                                              IReadOnlyList<OshLeaveRegisterRow> Rows,
                                              string ReviewReference)
{
    public Guid? BranchId { get; init; }
}