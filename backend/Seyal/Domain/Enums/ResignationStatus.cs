using System.ComponentModel.DataAnnotations;

namespace Seyal.Domain.Enums;

public enum ResignationStatus
{
    [Display(Name = "Pending Review")] Pending,
    [Display(Name = "Approved")] Approved,
    [Display(Name = "Rejected")] Rejected,
    [Display(Name = "Withdrawn")] Withdrawn,

    [Display(Name = "Withdrawal Pending Review")]
    WithdrawalPending
}