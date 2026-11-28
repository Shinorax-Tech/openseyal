using System.ComponentModel.DataAnnotations;

namespace Seyal.Domain.Enums;

public enum MidMonthJoinBehavior
{
    [Display(
        Name = "Process in Current Cycle",
        Description = "Calculate and disburse prorated salary during the joining month cycle")]
    ProcessInCurrentCycle,

    [Display(
        Name = "Defer to Next Cycle",
        Description = "Hold joining month prorated salary and disburse as arrears in the following month")]
    DeferToNextCycle
}