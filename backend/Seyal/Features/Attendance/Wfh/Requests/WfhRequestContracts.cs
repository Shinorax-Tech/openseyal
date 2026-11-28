using System.Text.Json.Serialization;
using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;

namespace Seyal.Features.Attendance.Wfh;

[ApiResource("WfhRequests")]
public class WfhRequestResponse : ApprovalResponse
{
    [JsonIgnore]
    public override Guid ApprovalRequestId => Id;

    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string? EmployeeCode { get; set; }
    public string? EmployeeProfileImageUrl { get; set; }

    public string? EmployeeName { get; set; }
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal TotalDays { get; set; }
    public bool IsHalfDay { get; set; }
    public string Reason { get; set; } = "";
    public RequestStatus Status { get; set; }
    public Guid? ApprovedById { get; set; }
    public string? ApprovedByName { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? RejectedAt { get; set; }
    public string? RejectedReason { get; set; }
    public DateTime? CancelledAt { get; set; }
    public DateTime? DeletedAt { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = "";

    public static WfhRequestResponse From(WfhRequest r, string? profileImageUrl)
        => new()
        {
            Id = r.Id, EmployeeId = r.EmployeeId, EmployeeCode = r.Employee.EmployeeCode,
            EmployeeProfileImageUrl = profileImageUrl,
            EmployeeName = r.Employee.User is { } user ? user.FirstName + " " + user.LastName : string.Empty,
            BranchId = r.BranchId, BranchName = r.BranchName,
            DepartmentId = r.DepartmentId, DepartmentName = r.DepartmentName,
            StartDate = r.StartDate, EndDate = r.EndDate, TotalDays = r.TotalDays, IsHalfDay = r.IsHalfDay,
            Reason = r.Reason, Status = r.Status, ApprovedById = r.ApprovedById,
            ApprovedAt = r.ApprovedAt,
            RejectedAt = r.RejectedAt, RejectedReason = r.RejectedReason, CancelledAt = r.CancelledAt,
            DeletedAt = r.DeletedAt, ConcurrencyToken = r.xmin.ToString()
        };
}

internal static class WfhResponseNames
{
    public static async Task PopulateAsync(AppDbContext db,
                                           IEnumerable<WfhRequestResponse> responses,
                                           CancellationToken ct)
    {
        var rows = responses.Where(r => r.ApprovedById.HasValue).ToArray();
        var ids = rows.Select(r => r.ApprovedById!.Value).Distinct().ToArray();
        var names = await db.Employees.IgnoreQueryFilters(["SoftDelete"])
                            .Where(e => ids.Contains(e.Id))
                            .Select(e => new { e.Id, Name = e.User.FirstName + " " + e.User.LastName })
                            .ToDictionaryAsync(e => e.Id, e => e.Name, ct);
        foreach (var row in rows)
            row.ApprovedByName = names.GetValueOrDefault(row.ApprovedById!.Value);
    }
}

public class WfhActionRequest : WfhIdRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = "";

    public string? Reason { get; set; }
}

public class WfhActionRequestValidator : Validator<WfhActionRequest>
{
    public WfhActionRequestValidator()
    {
        RuleFor(x => x.Reason).MaximumLength(2000);
    }
}