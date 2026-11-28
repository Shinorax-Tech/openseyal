using System.Linq.Expressions;
using Seyal.Domain.Entities;

namespace Seyal.Features.Attendance.Shifts;

[ApiResource("Shifts")]
public class ShiftResponse
{
    public static Expression<Func<Shift, ShiftResponse>> Projection { get; } = s => new()
    {
        DeletedAt = s.DeletedAt,
        Id = s.Id,
        Name = s.Name,
        BranchId = s.BranchId,
        BranchName = s.Branch == null ? null : s.Branch.Name,
        StartTime = s.StartTime,
        EndTime = s.EndTime,
        WorkingPeriods = s.WorkingPeriods,
        ExpectedMinutes = s.ExpectedMinutes,
        CheckoutGraceMinutes = s.CheckoutGraceMinutes,
        MaximumOpenMinutes = s.MaximumOpenMinutes,
        GracePeriodMinutes = s.GracePeriodMinutes,
        IsFlexibleHours = s.IsFlexibleHours,
        IsRemoteAllowed = s.IsRemoteAllowed,
        EmployeeCount = s.Assignments.Select(a => a.EmployeeId).Distinct().Count(),
        ConcurrencyToken = s.xmin.ToString()
    };

    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public List<ShiftWorkingPeriod> WorkingPeriods { get; set; } = [];
    public int? ExpectedMinutes { get; set; }
    public int CheckoutGraceMinutes { get; set; } = 120;
    public int MaximumOpenMinutes { get; set; } = 1440;
    public int GracePeriodMinutes { get; set; }
    public bool IsFlexibleHours { get; set; }
    public bool IsRemoteAllowed { get; set; }

    [ApiField(Filterable = false, Sortable = false)]
    public int EmployeeCount { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}