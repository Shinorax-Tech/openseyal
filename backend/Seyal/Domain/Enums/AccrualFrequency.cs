using System.ComponentModel.DataAnnotations;

namespace Seyal.Domain.Enums;

public enum AccrualFrequency
{
    [Display(Name = "Monthly (Recurring per month)", Description = "Leave balance accrues on a monthly basis")]
    Monthly,

    [Display(Name = "Quarterly (Every 3 months)", Description = "Leave balance accrues every three calendar months")]
    Quarterly,

    [Display(Name = "Half-Yearly (Every 6 months)", Description = "Leave balance accrues every six calendar months")]
    HalfYearly,

    [Display(
        Name = "Yearly (Upfront on configured reset month)",
        Description = "Full annual leave balance accrues upfront at the start of the configured leave year")]
    Yearly
}