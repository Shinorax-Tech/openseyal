using System.Text.Json.Serialization;
using FluentValidation;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;

namespace Seyal.Features.Payroll.ReimbursementClaims;

[ApiResource("ReimbursementClaims")]
public class ReimbursementClaimResponse : ApprovalResponse
{
    public CurrencyCode Currency { get; set; } = CurrencyCode.XXX;

    [JsonIgnore]
    public override Guid ApprovalRequestId => Id;

    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string? EmployeeCode { get; set; }
    public string? EmployeeProfileImageUrl { get; set; }

    public string EmployeeName { get; set; } = string.Empty;
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public Guid ReimbursementComponentId { get; set; }
    public string ReimbursementComponentName { get; set; } = string.Empty;
    public string ClaimNumber { get; set; } = string.Empty;
    public DateOnly ClaimDate { get; set; }
    public decimal ReservedAmount { get; set; }
    public decimal ClaimedAmount { get; set; }
    public decimal ApprovedAmount { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? RejectedReason { get; set; }
    public RequestStatus Status { get; set; }
    public Guid? ProofFileId { get; set; }
    public string? ProofFileName { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}

public class CreateMyReimbursementClaimRequest
{
    public Guid ReimbursementComponentId { get; set; }
    public DateOnly ClaimDate { get; set; }
    public decimal ClaimedAmount { get; set; }
    public string Description { get; set; } = string.Empty;
    public Guid? ProofFileId { get; set; }
}

public class UpdateMyReimbursementClaimRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Guid ReimbursementComponentId { get; set; }
    public DateOnly ClaimDate { get; set; }
    public decimal ClaimedAmount { get; set; }
    public string Description { get; set; } = string.Empty;
    public Guid? ProofFileId { get; set; }
}

public class CreateMyReimbursementClaimValidator : Validator<CreateMyReimbursementClaimRequest>
{
    public CreateMyReimbursementClaimValidator()
    {
        RuleFor(x => x.ReimbursementComponentId).NotEmpty();
        RuleFor(x => x.ClaimedAmount).GreaterThan(0);
        RuleFor(x => x.Description).MaximumLength(1024);
    }
}

public class UpdateMyReimbursementClaimValidator : Validator<UpdateMyReimbursementClaimRequest>
{
    public UpdateMyReimbursementClaimValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.IfMatch).NotEmpty();
        RuleFor(x => x.ReimbursementComponentId).NotEmpty();
        RuleFor(x => x.ClaimedAmount).GreaterThan(0);
        RuleFor(x => x.Description).MaximumLength(1024);
    }
}