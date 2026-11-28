using System.ComponentModel.DataAnnotations;

namespace Seyal.Domain.Enums;

public enum LeavePolicyType
{
    [Display(Name = "Sick Leave (SL)", Description = "Medical recovery & health needs")]
    Sick = LeaveType.Sick,

    [Display(Name = "Casual Leave (CL)", Description = "Short personal leaves & emergencies")]
    Casual = LeaveType.Casual,

    [Display(Name = "Parental", Description = "Statutory maternity/paternity support")]
    Parental = LeaveType.Parental,

    [Display(Name = "Flexible", Description = "Cultural or optional festival leaves")]
    Flexible = LeaveType.Flexible,

    [Display(Name = "Unpaid", Description = "Approved unpaid absence")]
    Unpaid = LeaveType.Unpaid,

    [Display(Name = "Optional Holiday", Description = "Floating organization or religious observance holiday")]
    OptionalHoliday = LeaveType.OptionalHoliday,

    [Display(Name = "Compensatory Off (Comp-Off)", Description = "Credits earned for working on weekends/holidays")]
    CompOff = LeaveType.CompOff
}