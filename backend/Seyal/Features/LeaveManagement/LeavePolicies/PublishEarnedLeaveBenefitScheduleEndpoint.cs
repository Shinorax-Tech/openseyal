using FluentValidation;
using Npgsql;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

/// <summary>Schedules a organization benefit for a future date. Null terms return a branch to organization inheritance.</summary>
public sealed record PublishEarnedLeaveBenefitScheduleRequest
{
    public Guid? BranchId { get; init; }
    public DateOnly EffectiveFrom { get; init; }
    public EarnedLeaveBenefitTerms? Terms { get; init; }
}

public sealed class PublishEarnedLeaveBenefitScheduleValidator : Validator<PublishEarnedLeaveBenefitScheduleRequest>
{
    public PublishEarnedLeaveBenefitScheduleValidator()
    {
        RuleFor(x => x.Terms).NotNull().When(x => x.BranchId == null);
        When(
            x => x.Terms != null,
            () =>
            {
                RuleFor(x => x.Terms!.CreditFrequency).IsInEnum();
                RuleFor(x => x.Terms!.FirstCredit).IsInEnum();
                RuleFor(x => x.Terms!.LeaveYearStartMonth).InclusiveBetween(1, 12);
                RuleFor(x => x.Terms!.EligibilityAfterDays).InclusiveBetween(0, 3660);
                RuleFor(x => x.Terms!.MaxBalanceDays).InclusiveBetween(0, 3660);
                RuleFor(x => x.Terms!.JoiningGrantDays).InclusiveBetween(0, 3660);
                RuleFor(x => x.Terms!.CreditDays).InclusiveBetween(0, 3660);
                RuleFor(x => x.Terms!.CarryForwardDays).InclusiveBetween(0, 3660);
                RuleFor(x => x.Terms!).Must(p => p.JoiningGrantDays <= p.MaxBalanceDays &&
                                                 p.CarryForwardDays <= p.MaxBalanceDays);
            });
    }
}

public sealed class PublishEarnedLeaveBenefitScheduleEndpoint(AppDbContext db,
                                                              ICurrentUserService currentUser,
                                                              IEmployeeAssignmentService assignments)
    : Endpoint<PublishEarnedLeaveBenefitScheduleRequest, EarnedLeaveBenefitScheduleResponse>
{
    public override void Configure()
    {
        Post("earned-benefit-schedules");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesManage);
        Description(b => b.ClearDefaultProduces(200).Produces<EarnedLeaveBenefitScheduleResponse>(201));
    }

    public override async Task HandleAsync(PublishEarnedLeaveBenefitScheduleRequest req, CancellationToken ct)
    {
        currentUser.EnsureScope(AppPermissions.LeavesManage, req.BranchId);

        if (req.BranchId is { } branchId && !await db.Branches.AnyAsync(b => b.Id == branchId, ct))
            throw new ApiException(400, "Invalid branch selected.", nameof(req.BranchId));

        var organizationId = currentUser.OrganizationId!.Value;

        if (req.EffectiveFrom <= await assignments.TodayAsync(organizationId, ct))
        {
            throw new ApiException(
                400,
                "Published benefits must take effect on a future organization date.",
                nameof(req.EffectiveFrom));
        }

        var schedule = ToSchedule(req);
        schedule.OrganizationId = organizationId;
        db.EarnedLeaveBenefitSchedules.Add(schedule);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                           {
                                               SqlState: PostgresErrorCodes.UniqueViolation
                                           })
        {
            throw new ApiException(409, "A benefit schedule is already published for this scope and effective date.");
        }

        await Send.CreatedAtAsync<GetEarnedLeaveBenefitScheduleVersionEndpoint>(
            new { id = schedule.Id },
            EarnedLeaveBenefitScheduleResponse.From(schedule),
            cancellation: ct);
    }

    internal static EarnedLeaveBenefitSchedule ToSchedule(PublishEarnedLeaveBenefitScheduleRequest req)
    {
        var terms = req.Terms ?? new();

        return new()
        {
            BranchId = req.BranchId,
            EffectiveFrom = req.EffectiveFrom,
            InheritOrganization = req.Terms == null,
            JoiningGrantDays = terms.JoiningGrantDays,
            CreditDays = terms.CreditDays,
            CreditFrequency = terms.CreditFrequency,
            EligibilityAfterDays = terms.EligibilityAfterDays,
            FirstCredit = terms.FirstCredit,
            LeaveYearStartMonth = terms.LeaveYearStartMonth,
            MaxBalanceDays = terms.MaxBalanceDays,
            CarryForwardDays = terms.CarryForwardDays,
            AllowOrganizationEncashment = terms.AllowOrganizationEncashment
        };
    }
}