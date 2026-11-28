using System.Linq.Expressions;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;

namespace Seyal.Features.Attendance.Policies;

[ApiResource("AttendancePolicies")]
public class AttendancePolicyResponse
{
    public static Expression<Func<AttendancePolicy, AttendancePolicyResponse>> Projection { get; } = p => new()
    {
        DeletedAt = p.DeletedAt,
        Id = p.Id, BranchId = p.BranchId, BranchName = p.Branch != null ? p.Branch.Name : null,
        FullDayHours = p.FullDayHours, HalfDayHours = p.HalfDayHours, OvertimeHours = p.OvertimeHours,
        AllowedPunchMethods = p.AllowedPunchMethods, RequireLocationVerification = p.RequireLocationVerification,
        AllowEmployeeRegularization = p.AllowEmployeeRegularization, TrackingMode = p.TrackingMode,
        PingInterval = (LocationPingInterval?)p.LocationPingIntervalMinutes,
        AutoCheckoutOnMissingPings = p.AutoCheckoutOnMissingPings,
        ConcurrencyToken = p.xmin.ToString()
    };

    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public decimal FullDayHours { get; set; }
    public decimal HalfDayHours { get; set; }
    public decimal? OvertimeHours { get; set; }
    public PunchMethod AllowedPunchMethods { get; set; }
    public bool RequireLocationVerification { get; set; }
    public bool AllowEmployeeRegularization { get; set; }

    public LocationTrackingMode TrackingMode { get; set; }
    public LocationPingInterval? PingInterval { get; set; }
    public bool AutoCheckoutOnMissingPings { get; set; }

    [ApiField(Label = "Default Policy", Filterable = false, Sortable = false)]
    public bool IsDefault => BranchId == null;

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}