using System.Linq.Expressions;
using Seyal.Domain.Entities.Leave;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

/// <summary>A published statutory coverage selection. BranchId identifies its source scope.</summary>
public sealed record EarnedLeaveCoverageResponse
{
    internal static readonly Expression<Func<EarnedLeaveCoverage, EarnedLeaveCoverageResponse>> Projection =
        coverage => new()
        {
            Id = coverage.Id,
            BranchId = coverage.BranchId,
            EffectiveFrom = coverage.EffectiveFrom,
            Regime = coverage.Regime,
            AppropriateGovernment = coverage.AppropriateGovernment,
            ApprovalReference = coverage.ApprovalReference,
            EmployeeId = coverage.EmployeeId,
            DesignationId = coverage.DesignationId,
            OshWorkerCategory = coverage.OshWorkerCategory,
            ApprovedOshRounding = coverage.ApprovedOshRounding,
            AutoPost = coverage.AutoPost,
            ReviewedTamilNaduServiceStart = coverage.ReviewedTamilNaduServiceStart,
            CombinedTreatment = coverage.CombinedTreatment
        };

    internal static readonly Func<EarnedLeaveCoverage, EarnedLeaveCoverageResponse> From = Projection.Compile();
    public Guid Id { get; init; }
    public Guid? BranchId { get; init; }
    public DateOnly EffectiveFrom { get; init; }
    public EarnedLeaveRegime Regime { get; init; }
    public OshAppropriateGovernment? AppropriateGovernment { get; init; }
    public string? ApprovalReference { get; init; }
    public Guid? EmployeeId { get; init; }
    public Guid? DesignationId { get; init; }
    public OshWorkerCategory? OshWorkerCategory { get; init; }
    public StatutoryEarnedLeaveRounding? ApprovedOshRounding { get; init; }
    public bool AutoPost { get; init; }
    public DateOnly? ReviewedTamilNaduServiceStart { get; init; }
    public CombinedEarnedLeaveTreatment? CombinedTreatment { get; init; }
}