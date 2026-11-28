using System.Linq.Expressions;
using Seyal.Domain.Entities;
using Seyal.Features.Common;

namespace Seyal.Features.Attendance.Sessions;

[ApiResource("AttendanceSessions")]
public class SessionResponse
{
    public static Expression<Func<AttendanceSession, SessionResponse>> Projection { get; } = session => new()
    {
        DeletedAt = session.DeletedAt,
        Id = session.Id,
        EmployeeId = session.EmployeeId,
        EmployeeCode = session.Employee.EmployeeCode,
        EmployeeName = $"{session.Employee.User.FirstName} {session.Employee.User.LastName}".Trim(),
        BranchId = session.BranchId,
        BranchName = session.BranchName,
        DepartmentId = session.DepartmentId,
        DepartmentName = session.DepartmentName,
        Date = session.Date,
        CheckIn = session.CheckIn,
        CheckOut = session.CheckOut,
        TotalMinutes = session.TotalMinutes,
        ConcurrencyToken = session.xmin.ToString()
    };

    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }

    [ApiField(Ignore = true)]
    public bool CanEdit { get; set; }

    [ApiField(Ignore = true)]
    public RecordActionDenialCode? EditDenialReason { get; set; }

    [ApiField(Ignore = true)]
    public bool CanDelete { get; set; }

    [ApiField(Ignore = true)]
    public bool CanRestore { get; set; }

    [ApiField(Ignore = true)]
    public RecordActionDenialCode? DeleteDenialReason { get; set; }

    [ApiField(Ignore = true)]
    public RecordActionDenialCode? RestoreDenialReason { get; set; }

    public Guid EmployeeId { get; set; }
    public string? EmployeeCode { get; set; }
    public string EmployeeName { get; set; } = string.Empty;

    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }

    public DateOnly Date { get; set; }

    [ApiField(Label = "Check In")]
    public DateTime CheckIn { get; set; }

    public DateTime? CheckOut { get; set; }
    public int? TotalMinutes { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}

public class ClockInRequest
{
    public double? Lat { get; set; }
    public double? Lng { get; set; }
    public double? AccuracyMeters { get; set; }
}

public class ClockOutRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public double? Lat { get; set; }
    public double? Lng { get; set; }
    public double? AccuracyMeters { get; set; }
}