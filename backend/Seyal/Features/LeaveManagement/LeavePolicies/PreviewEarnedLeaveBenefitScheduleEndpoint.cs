using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

/// <summary>Previews proposed organization terms with a reviewed starting balance and joining date.</summary>
public sealed record PreviewEarnedLeaveBenefitScheduleRequest
{
    public PublishEarnedLeaveBenefitScheduleRequest Schedule { get; init; } = new();
    public DateOnly JoinedAt { get; init; }
    public DateOnly Through { get; init; }
    public decimal OpeningOrganizationDays { get; init; }
    public decimal PendingOrganizationDays { get; init; }
}

/// <summary>Organization benefit movements under the supplied scenario.</summary>
public sealed record PreviewEarnedLeaveBenefitMovement(DateOnly Date,
                                                       decimal JoiningDays,
                                                       decimal PeriodDays,
                                                       decimal LapsedDays,
                                                       decimal ClosingOrganizationDays);

public sealed record PreviewEarnedLeaveBenefitScheduleResponse(decimal ClosingOrganizationDays,
                                                               IReadOnlyList<PreviewEarnedLeaveBenefitMovement>
                                                                   Movements);

public sealed class PreviewEarnedLeaveBenefitScheduleValidator : Validator<PreviewEarnedLeaveBenefitScheduleRequest>
{
    public PreviewEarnedLeaveBenefitScheduleValidator()
    {
        RuleFor(x => x.Schedule).Cascade(CascadeMode.Stop).NotNull()
                                .SetValidator(new PublishEarnedLeaveBenefitScheduleValidator());
        RuleFor(x => x.JoinedAt).Must(date => date.Year is >= 1900 and <= 9998);
        RuleFor(x => x.Through).Must((req, date) => req.Schedule is { EffectiveFrom.Year: >= 1900 } &&
                                                    date.Year <= 9998 &&
                                                    date >= req.JoinedAt &&
                                                    date >= req.Schedule.EffectiveFrom &&
                                                    date.DayNumber - req.Schedule.EffectiveFrom.DayNumber <= 366);
        RuleFor(x => x.OpeningOrganizationDays).InclusiveBetween(0m, 3660m);
        RuleFor(x => x.PendingOrganizationDays).GreaterThanOrEqualTo(0m)
                                               .LessThanOrEqualTo(x => x.OpeningOrganizationDays);
    }
}

public sealed class PreviewEarnedLeaveBenefitScheduleEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<PreviewEarnedLeaveBenefitScheduleRequest, PreviewEarnedLeaveBenefitScheduleResponse>
{
    public override void Configure()
    {
        Post("earned-benefit-schedules/preview");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesManage);
    }

    public override async Task HandleAsync(PreviewEarnedLeaveBenefitScheduleRequest req, CancellationToken ct)
    {
        user.EnsureScope(AppPermissions.LeavesManage, req.Schedule.BranchId);

        if (req.Schedule.BranchId is { } branchId && !await db.Branches.AnyAsync(b => b.Id == branchId, ct))
            throw new ApiException(400, "Invalid branch selected.");

        var proposed = req.Schedule.Terms != null
                           ? PublishEarnedLeaveBenefitScheduleEndpoint.ToSchedule(req.Schedule)
                           : null;
        var start = req.JoinedAt > req.Schedule.EffectiveFrom ? req.JoinedAt : req.Schedule.EffectiveFrom;
        var movements = new List<PreviewEarnedLeaveBenefitMovement>();
        var organizationScheduleHistory = proposed == null
                                              ? await db.EarnedLeaveBenefitSchedules.AsNoTracking()
                                                        .Where(s => s.BranchId == null &&
                                                                    s.EffectiveFrom <= req.Through)
                                                        .OrderByDescending(s => s.EffectiveFrom).ToListAsync(ct)
                                              : [];

        if (proposed == null && organizationScheduleHistory.Count == 0)
            throw new ApiException(409, "A published organization schedule is required to preview inheritance.");

        var balance = req.OpeningOrganizationDays;

        for (var date = start; date <= req.Through; date = date.AddDays(1))
        {
            var schedule = proposed ?? organizationScheduleHistory.FirstOrDefault(s => s.EffectiveFrom <= date);

            if (schedule == null)
                continue;

            var carried = date.Day == 1 && date.Month == schedule.LeaveYearStartMonth
                              ? Math.Min(balance, Math.Max(req.PendingOrganizationDays, schedule.CarryForwardDays))
                              : balance;
            var lapsed = balance - carried;
            var joining = date == req.JoinedAt
                              ? Math.Min(schedule.JoiningGrantDays, Math.Max(0m, schedule.MaxBalanceDays - carried))
                              : 0m;
            var period = Math.Min(
                EarnedLeaveBenefitReconciler.CalculateCredit(schedule, req.JoinedAt, date),
                Math.Max(0m, schedule.MaxBalanceDays - carried - joining));
            balance = carried + joining + period;
            if (joining > 0m || period > 0m || lapsed > 0m)
                movements.Add(new(date, joining, period, lapsed, balance));
        }

        await Send.OkAsync(new(balance, movements), ct);
    }
}