using Seyal.Domain.Entities;
using Seyal.Domain.Enums;

namespace Seyal.Features.Attendance.Wfh;

public class WfhBalanceResponse
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string? EmployeeCode { get; set; }
    public string? EmployeeName { get; set; }
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public WfhAllocationPeriod Period { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public decimal AllottedDays { get; set; }
    public decimal AdjustmentDays { get; set; }
    public decimal UsedDays { get; set; }
    public decimal PendingDays { get; set; }
    public decimal AvailableDays { get; set; }
    public DateTime? DeletedAt { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = "";

    public static WfhBalanceResponse From(WfhBalance b)
        => new()
        {
            Id = b.Id, EmployeeId = b.EmployeeId, EmployeeCode = b.Employee.EmployeeCode,
            EmployeeName = b.Employee.User is { } user ? user.FirstName + " " + user.LastName : string.Empty,
            BranchId = b.Employee.BranchId, BranchName = b.Employee.Branch?.Name,
            DepartmentId = b.Employee.DepartmentId, DepartmentName = b.Employee.Department?.Name,
            Period = b.Period, PeriodStart = b.PeriodStart, PeriodEnd = b.PeriodEnd,
            AllottedDays = b.AllottedDays, AdjustmentDays = b.AdjustmentDays,
            UsedDays = b.UsedDays, PendingDays = b.PendingDays,
            AvailableDays = b.AvailableDays, DeletedAt = b.DeletedAt, ConcurrencyToken = b.xmin.ToString()
        };
}