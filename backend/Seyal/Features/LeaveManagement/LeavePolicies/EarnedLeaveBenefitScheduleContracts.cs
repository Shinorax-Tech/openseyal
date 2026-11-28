using System.Linq.Expressions;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

/// <summary>Organization-funded earned-leave benefit settings.</summary>
public sealed record EarnedLeaveBenefitTerms
{
    public decimal JoiningGrantDays { get; init; }
    public decimal CreditDays { get; init; }
    public AccrualFrequency CreditFrequency { get; init; }
    public int EligibilityAfterDays { get; init; }
    public EarnedLeaveFirstCredit FirstCredit { get; init; }
    public int LeaveYearStartMonth { get; init; } = 1;
    public decimal MaxBalanceDays { get; init; }
    public decimal CarryForwardDays { get; init; }
    public bool AllowOrganizationEncashment { get; init; }
}

/// <summary>Effective-dated organization benefit terms and the scope that supplied them.</summary>
public sealed record EarnedLeaveBenefitScheduleResponse
{
    internal static readonly Expression<Func<EarnedLeaveBenefitSchedule, EarnedLeaveBenefitScheduleResponse>>
        Projection =
            schedule => new()
            {
                Id = schedule.Id,
                BranchId = schedule.BranchId,
                EffectiveFrom = schedule.EffectiveFrom,
                Terms = schedule.InheritOrganization
                            ? null
                            : new()
                            {
                                JoiningGrantDays = schedule.JoiningGrantDays,
                                CreditDays = schedule.CreditDays,
                                CreditFrequency = schedule.CreditFrequency,
                                EligibilityAfterDays = schedule.EligibilityAfterDays,
                                FirstCredit = schedule.FirstCredit,
                                LeaveYearStartMonth = schedule.LeaveYearStartMonth,
                                MaxBalanceDays = schedule.MaxBalanceDays,
                                CarryForwardDays = schedule.CarryForwardDays,
                                AllowOrganizationEncashment = schedule.AllowOrganizationEncashment
                            }
            };

    internal static readonly Func<EarnedLeaveBenefitSchedule, EarnedLeaveBenefitScheduleResponse> From =
        Projection.Compile();

    public Guid Id { get; init; }
    public Guid? BranchId { get; init; }
    public DateOnly EffectiveFrom { get; init; }
    public EarnedLeaveBenefitTerms? Terms { get; init; }
}

/// <summary>Identifies a published earned-leave version.</summary>
public sealed record GetEarnedLeaveVersionRequest(Guid Id);