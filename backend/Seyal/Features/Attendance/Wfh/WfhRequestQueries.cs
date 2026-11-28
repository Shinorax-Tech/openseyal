using Seyal.Domain.Entities;

namespace Seyal.Features.Attendance.Wfh;

public static class WfhRequestQueries
{
    public static IQueryable<WfhRequestResponse> Project(IQueryable<WfhRequest> q, string cdnPrefix)
        => q.Select(r => new WfhRequestResponse
        {
            Id = r.Id, EmployeeId = r.EmployeeId, EmployeeCode = r.Employee.EmployeeCode,
            EmployeeProfileImageUrl =
                r.Employee.ProfileImage != null ? cdnPrefix + r.Employee.ProfileImage.ObjectKey : null,
            EmployeeName = r.Employee.User.FirstName + " " + r.Employee.User.LastName,
            BranchId = r.BranchId,
            BranchName = r.BranchName,
            DepartmentId = r.DepartmentId,
            DepartmentName = r.DepartmentName,
            StartDate = r.StartDate, EndDate = r.EndDate, TotalDays = r.TotalDays, IsHalfDay = r.IsHalfDay,
            Reason = r.Reason, Status = r.Status, ApprovedById = r.ApprovedById,
            ApprovedAt = r.ApprovedAt,
            RejectedAt = r.RejectedAt, RejectedReason = r.RejectedReason, CancelledAt = r.CancelledAt,
            DeletedAt = r.DeletedAt, ConcurrencyToken = r.xmin.ToString()
        });
}