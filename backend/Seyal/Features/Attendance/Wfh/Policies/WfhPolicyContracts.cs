using Seyal.Domain.Entities;
using Seyal.Domain.Enums;

namespace Seyal.Features.Attendance.Wfh;

public class WfhPolicyInput
{
    public Guid? BranchId { get; set; }
    public bool IsEnabled { get; set; } = true;
    public WfhAllocationPeriod Period { get; set; } = WfhAllocationPeriod.Monthly;
    public int ResetMonth { get; set; } = 1;
    public decimal AllottedDays { get; set; }
    public bool AllowHalfDay { get; set; } = true;
    public int MinimumNoticeDays { get; set; }
    public int? AllowConsecutiveDaysLimit { get; set; }
    public bool RequireManagerApproval { get; set; } = true;
}

[ApiResource("WfhPolicies")]
public class WfhPolicyResponse
{
    public Guid Id { get; set; }
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public bool IsEnabled { get; set; }
    public WfhAllocationPeriod Period { get; set; }
    public int ResetMonth { get; set; }
    public decimal AllottedDays { get; set; }
    public bool AllowHalfDay { get; set; }
    public int MinimumNoticeDays { get; set; }
    public int? AllowConsecutiveDaysLimit { get; set; }
    public bool RequireManagerApproval { get; set; }
    public DateTime? DeletedAt { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = "";

    public static WfhPolicyResponse From(WfhPolicy p)
        => new()
        {
            Id = p.Id, BranchId = p.BranchId, BranchName = p.Branch?.Name, IsEnabled = p.IsEnabled,
            Period = p.Period, ResetMonth = p.ResetMonth, AllottedDays = p.AllottedDays, AllowHalfDay = p.AllowHalfDay,
            MinimumNoticeDays = p.MinimumNoticeDays, AllowConsecutiveDaysLimit = p.AllowConsecutiveDaysLimit,
            RequireManagerApproval = p.RequireManagerApproval, DeletedAt = p.DeletedAt,
            ConcurrencyToken = p.xmin.ToString()
        };
}