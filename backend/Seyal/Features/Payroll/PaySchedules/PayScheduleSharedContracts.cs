using FluentValidation;
using Seyal.Domain.Enums;

namespace Seyal.Features.Payroll.PaySchedules;

[ApiResource("PaySchedules")]
public class PayScheduleResponse
{
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public PayScheduleType PayScheduleType { get; set; }
    public PayDayType PayDay { get; set; }
    public int? CustomPayDay { get; set; }
    public WorkingDaysCalculationType WorkingDaysCalculationType { get; set; }
    public int? FixedWorkingDays { get; set; }
    public bool IncludeHolidays { get; set; }
    public bool IncludeWeekends { get; set; }
    public MidMonthJoinBehavior MidMonthJoinBehavior { get; set; }
    public int? DeferralCutoffDay { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}

public class CreatePayScheduleRequest
{
    public PayScheduleType PayScheduleType { get; set; }
    public PayDayType PayDay { get; set; }
    public int? CustomPayDay { get; set; }
    public WorkingDaysCalculationType WorkingDaysCalculationType { get; set; }
    public int? FixedWorkingDays { get; set; }
    public bool IncludeHolidays { get; set; }
    public bool IncludeWeekends { get; set; }
    public MidMonthJoinBehavior MidMonthJoinBehavior { get; set; }
    public int? DeferralCutoffDay { get; set; }
}

public class UpdatePayScheduleRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public PayScheduleType PayScheduleType { get; set; }
    public PayDayType PayDay { get; set; }
    public int? CustomPayDay { get; set; }
    public WorkingDaysCalculationType WorkingDaysCalculationType { get; set; }
    public int? FixedWorkingDays { get; set; }
    public bool IncludeHolidays { get; set; }
    public bool IncludeWeekends { get; set; }
    public MidMonthJoinBehavior MidMonthJoinBehavior { get; set; }
    public int? DeferralCutoffDay { get; set; }
}

public class CreatePayScheduleValidator : Validator<CreatePayScheduleRequest>
{
    public CreatePayScheduleValidator()
    {
        RuleFor(x => x.PayScheduleType).IsInEnum();
        RuleFor(x => x.PayDay).IsInEnum();
        RuleFor(x => x.WorkingDaysCalculationType).IsInEnum();

        RuleFor(x => x.CustomPayDay)
            .NotNull()
            .WithMessage("CustomPayDay is required when PayDay is CustomDay.")
            .When(x => x.PayDay == PayDayType.CustomDay);

        RuleFor(x => x.CustomPayDay)
            .InclusiveBetween(1, 31)
            .WithMessage("CustomPayDay must be between 1 and 31.")
            .When(x => x.CustomPayDay.HasValue);

        RuleFor(x => x.FixedWorkingDays)
            .NotNull()
            .WithMessage("FixedWorkingDays is required when WorkingDaysCalculationType is FixedWorkingDaysPerMonth.")
            .When(x => x.WorkingDaysCalculationType == WorkingDaysCalculationType.FixedWorkingDaysPerMonth);

        RuleFor(x => x.FixedWorkingDays)
            .InclusiveBetween(1, 31)
            .WithMessage("FixedWorkingDays must be between 1 and 31.")
            .When(x => x.FixedWorkingDays.HasValue);

        RuleFor(x => x.MidMonthJoinBehavior).IsInEnum();
        RuleFor(x => x.DeferralCutoffDay)
            .InclusiveBetween(1, 31)
            .WithMessage(
                "DeferralCutoffDay represents the literal calendar date (e.g., 20 for the 20th of the month) and must be between 1 and 31.")
            .When(x => x.DeferralCutoffDay.HasValue);
    }
}

public class UpdatePayScheduleValidator : Validator<UpdatePayScheduleRequest>
{
    public UpdatePayScheduleValidator()
    {
        RuleFor(x => x.PayScheduleType).IsInEnum();
        RuleFor(x => x.PayDay).IsInEnum();
        RuleFor(x => x.WorkingDaysCalculationType).IsInEnum();

        RuleFor(x => x.CustomPayDay)
            .NotNull()
            .WithMessage("CustomPayDay is required when PayDay is CustomDay.")
            .When(x => x.PayDay == PayDayType.CustomDay);

        RuleFor(x => x.CustomPayDay)
            .InclusiveBetween(1, 31)
            .WithMessage("CustomPayDay must be between 1 and 31.")
            .When(x => x.CustomPayDay.HasValue);

        RuleFor(x => x.FixedWorkingDays)
            .NotNull()
            .WithMessage("FixedWorkingDays is required when WorkingDaysCalculationType is FixedWorkingDaysPerMonth.")
            .When(x => x.WorkingDaysCalculationType == WorkingDaysCalculationType.FixedWorkingDaysPerMonth);

        RuleFor(x => x.FixedWorkingDays)
            .InclusiveBetween(1, 31)
            .WithMessage("FixedWorkingDays must be between 1 and 31.")
            .When(x => x.FixedWorkingDays.HasValue);

        RuleFor(x => x.MidMonthJoinBehavior).IsInEnum();
        RuleFor(x => x.DeferralCutoffDay)
            .InclusiveBetween(1, 31)
            .WithMessage(
                "DeferralCutoffDay represents the literal calendar date (e.g., 20 for the 20th of the month) and must be between 1 and 31.")
            .When(x => x.DeferralCutoffDay.HasValue);
    }
}