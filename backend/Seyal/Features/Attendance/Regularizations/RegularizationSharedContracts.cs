using System.Linq.Expressions;
using System.Text.Json.Serialization;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;

namespace Seyal.Features.Attendance.Regularizations;

[ApiResource("AttendanceRegularizations", Operations = ApiOps.Read | ApiOps.Create)]
public class RegularizationResponse : ApprovalResponse
{
    public DateTime? DeletedAt { get; set; }

    [JsonIgnore]
    public override Guid ApprovalRequestId => Id;

    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string? EmployeeCode { get; set; }
    public string? EmployeeProfileImageUrl { get; set; }

    public string EmployeeName { get; set; } = "";
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = "";
    public Guid? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public Guid? SessionId { get; set; }
    public Guid? ResultingSessionId { get; set; }
    public DateOnly Date { get; set; }
    public DateTime CheckIn { get; set; }
    public DateTime? CheckOut { get; set; }
    public string Timezone { get; set; } = "";
    public RegularizationReasonType ReasonType { get; set; }
    public string Reason { get; set; } = "";
    public RequestStatus Status { get; set; }
    public Guid? ApprovedById { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public Guid? RejectedById { get; set; }
    public DateTime? RejectedAt { get; set; }
    public string? RejectedReason { get; set; }
    public DateTime? CancelledAt { get; set; }
    public DateTime CreatedAt { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = "";
}

public sealed class RegularizationMapper : Mapper<EmptyRequest, RegularizationResponse, AttendanceRegularizationRequest>
{
    internal static Expression<Func<AttendanceRegularizationRequest, RegularizationResponse>> Projection(
        string cdnPrefix)
        => r => new()
        {
            DeletedAt = r.DeletedAt, Id = r.Id, EmployeeId = r.EmployeeId, EmployeeCode = r.Employee.EmployeeCode,
            EmployeeProfileImageUrl =
                r.Employee.ProfileImage != null ? cdnPrefix + r.Employee.ProfileImage.ObjectKey : null,
            EmployeeName = r.Employee.User.FirstName + " " + r.Employee.User.LastName,
            BranchId = r.BranchId, BranchName = r.BranchName, DepartmentId = r.DepartmentId,
            DepartmentName = r.DepartmentName, SessionId = r.SessionId,
            ResultingSessionId = r.ResultingSessionId, Date = r.Date, CheckIn = r.CheckIn, CheckOut = r.CheckOut,
            Timezone = r.Timezone, ReasonType = r.ReasonType, Reason = r.Reason, Status = r.Status,
            ApprovedById = r.ApprovedById, ApprovedAt = r.ApprovedAt, RejectedById = r.RejectedById,
            RejectedAt = r.RejectedAt, RejectedReason = r.RejectedReason, CancelledAt = r.CancelledAt,
            CreatedAt = r.CreatedAt, ConcurrencyToken = r.xmin.ToString()
        };

    public RegularizationResponse FromEntity(AttendanceRegularizationRequest e, string cdnPrefix)
        => Projection(cdnPrefix).Compile()(e);
}

public class RegularizationIdRequest
{
    public Guid Id { get; set; }
}

public class RegularizationListQuery : GridifyQuery
{
    public bool ActionableOnly { get; set; }
}

public class RegularizationActionRequest : RegularizationIdRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = "";
}