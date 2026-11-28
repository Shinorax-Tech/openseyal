using System.Linq.Expressions;
using System.Text.Json.Serialization;
using FluentValidation;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;

namespace Seyal.Features.CoreHR.Resignations;

[ApiResource("Resignations", Operations = ApiOps.Read | ApiOps.Create)]
public class ResignationResponse : ApprovalResponse
{
    [JsonIgnore]
    public override Guid ApprovalRequestId => Id;

    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string? EmployeeCode { get; set; }
    public string? EmployeeProfileImageUrl { get; set; }

    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public Guid? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public DateOnly NoticeDate { get; set; }
    public DateOnly RequestedLastWorkingDay { get; set; }
    public DateOnly? ApprovedLastWorkingDay { get; set; }
    public int NoticePeriodDaysRequired { get; set; }
    public int NoticePeriodDaysServed { get; set; }
    public bool WaiveNoticeShortfall { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? EmployeeComments { get; set; }
    public ResignationStatus Status { get; set; }
    public Guid? ApprovedById { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public Guid? RejectedById { get; set; }
    public DateTime? RejectedAt { get; set; }
    public string? RejectedReason { get; set; }
    public DateTime? WithdrawnAt { get; set; }
    public string? WithdrawalReason { get; set; }
    public DateTime? WithdrawalRequestedAt { get; set; }
    public Guid? WithdrawalReviewedById { get; set; }
    public DateTime? WithdrawalReviewedAt { get; set; }
    public string? WithdrawalRejectedReason { get; set; }
    public Guid? EmployeeSeparationId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;

    public static Expression<Func<ResignationRequest, ResignationResponse>> Projection(string cdnPrefix)
        => r => new()
        {
            Id = r.Id,
            EmployeeId = r.EmployeeId,
            EmployeeName = r.Employee.User.FirstName + " " + r.Employee.User.LastName,
            EmployeeCode = r.Employee.EmployeeCode,
            EmployeeProfileImageUrl =
                r.Employee.ProfileImage != null ? cdnPrefix + r.Employee.ProfileImage.ObjectKey : null,
            BranchId = r.BranchId,
            BranchName = r.BranchName,
            DepartmentId = r.DepartmentId,
            DepartmentName = r.DepartmentName,
            NoticeDate = r.NoticeDate,
            RequestedLastWorkingDay = r.RequestedLastWorkingDay,
            ApprovedLastWorkingDay = r.ApprovedLastWorkingDay,
            NoticePeriodDaysRequired = r.NoticePeriodDaysRequired,
            NoticePeriodDaysServed = r.NoticePeriodDaysServed,
            WaiveNoticeShortfall = r.WaiveNoticeShortfall,
            Reason = r.Reason,
            EmployeeComments = r.EmployeeComments,
            Status = r.Status,
            ApprovedById = r.ApprovedById,
            ApprovedAt = r.ApprovedAt,
            RejectedById = r.RejectedById,
            RejectedAt = r.RejectedAt,
            RejectedReason = r.RejectedReason,
            WithdrawnAt = r.WithdrawnAt,
            WithdrawalReason = r.WithdrawalReason,
            WithdrawalRequestedAt = r.WithdrawalRequestedAt,
            WithdrawalReviewedById = r.WithdrawalReviewedById,
            WithdrawalReviewedAt = r.WithdrawalReviewedAt,
            WithdrawalRejectedReason = r.WithdrawalRejectedReason,
            EmployeeSeparationId = r.EmployeeSeparationId,
            CreatedAt = r.CreatedAt,
            DeletedAt = r.DeletedAt,
            ConcurrencyToken = r.xmin.ToString()
        };
}

public class ResignationIdRequest
{
    public Guid Id { get; set; }
}

public class WithdrawMyResignationRequest : ResignationIdRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public string? Reason { get; set; }
}

public sealed class WithdrawMyResignationRequestValidator : Validator<WithdrawMyResignationRequest>
{
    public WithdrawMyResignationRequestValidator()
    {
        RuleFor(r => r.Reason).MaximumLength(2000);
    }
}