using System.Text.Json.Serialization;
using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;

namespace Seyal.Features.LeaveManagement;

internal interface ILeaveRequestProofResponse
{
    Guid? ProofId { get; }
    string? ProofFileName { get; set; }
}

// Used by HR / Managers
[ApiResource("LeaveRequests")]
public class EmployeeLeaveRequestResponse : ApprovalResponse, ILeaveRequestProofResponse
{
    [JsonIgnore]
    public override Guid ApprovalRequestId => Id;

    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string? EmployeeCode { get; set; }
    public string? EmployeeProfileImageUrl { get; set; }

    public string EmployeeName { get; set; } = string.Empty;
    public string? DepartmentName { get; set; }
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public Guid? DepartmentId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public DateTime? PartialStartAt { get; set; }
    public DateTime? PartialEndAt { get; set; }
    public decimal TotalDays { get; set; }
    public string Reason { get; set; } = string.Empty;
    public RequestStatus Status { get; set; }
    public string? RejectedReason { get; set; }
    public LeaveType Type { get; set; }
    public DateTime CreatedAt { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;

    public Guid? ProofId { get; set; }
    public string? ProofFileName { get; set; }
}

// Used by the Employee themselves
public class MyLeaveRequestResponse : ApprovalResponse, ILeaveRequestProofResponse
{
    [JsonIgnore]
    public override Guid ApprovalRequestId => Id;

    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public DateTime? PartialStartAt { get; set; }
    public DateTime? PartialEndAt { get; set; }
    public decimal TotalDays { get; set; }
    public string Reason { get; set; } = string.Empty;
    public RequestStatus Status { get; set; }
    public string? RejectedReason { get; set; }
    public LeaveType Type { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? RejectedAt { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;

    public Guid? ProofId { get; set; }
    public string? ProofFileName { get; set; }
}

internal static class LeaveRequestResponseNames
{
    public static async Task PopulateAsync(AppDbContext db,
                                           IEnumerable<ILeaveRequestProofResponse> responses,
                                           CancellationToken ct)
    {
        var rows = responses.ToArray();
        var ids = rows.Where(r => r.ProofId.HasValue).Select(r => r.ProofId!.Value).Distinct().ToArray();
        var names = await db.Files.IgnoreQueryFilters(["SoftDelete"])
                            .Where(f => ids.Contains(f.Id))
                            .ToDictionaryAsync(f => f.Id, f => f.Name, ct);

        foreach (var response in rows)
        {
            if (response.ProofId.HasValue)
                response.ProofFileName = names.GetValueOrDefault(response.ProofId.Value);
        }
    }
}

public class LeaveBalanceResponse
{
    public LeaveType LeaveType { get; set; }
    public decimal AccruedBalance { get; set; }
    public decimal PendingDays { get; set; }
    public decimal StatutoryAccruedDays { get; set; }
    public decimal RefusedCarryForwardDays { get; set; }
    public decimal StatutoryPayableDays { get; set; }
    public decimal AvailableBalance => AccruedBalance - PendingDays;
}