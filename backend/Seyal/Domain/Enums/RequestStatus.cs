using System.ComponentModel.DataAnnotations;

namespace Seyal.Domain.Enums;

public enum RequestStatus
{
    [Display(Name = "Pending Approval", Description = "Awaiting review and approval from reporting supervisor or HR")]
    Pending,

    [Display(Name = "Approved", Description = "Application has been verified and approved")]
    Approved,

    [Display(Name = "Rejected", Description = "Application was declined by the supervisor")]
    Rejected,

    [Display(Name = "Cancelled", Description = "Application was withdrawn by the employee or revoked")]
    Cancelled
}