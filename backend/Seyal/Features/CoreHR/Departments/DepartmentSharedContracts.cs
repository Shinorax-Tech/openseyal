using System.Linq.Expressions;
using Seyal.Domain.Entities;

namespace Seyal.Features.CoreHR.Departments;

[ApiResource("Departments")]
public class DepartmentResponse
{
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int EmployeeCount { get; set; }

    [ApiField(Filterable = false, Sortable = false)]
    public string? ProfileImageUrl { get; set; }

    [ApiField(Ignore = true)]
    public string? ProfileImageConcurrencyToken { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;

    public static Expression<Func<Department, DepartmentResponse>> Projection(string cdnPrefix)
        => d => new()
        {
            DeletedAt = d.DeletedAt,
            Id = d.Id,
            BranchId = d.BranchId,
            BranchName = d.Branch.Name,
            Name = d.Name,
            EmployeeCount = d.Assignments.Select(a => a.EmployeeId).Distinct().Count(),
            ProfileImageUrl = d.ProfileImage != null ? cdnPrefix + d.ProfileImage.ObjectKey : null,
            ProfileImageConcurrencyToken =
                d.ProfileImage != null ? d.ProfileImage.xmin.ToString() : null,
            ConcurrencyToken = d.xmin.ToString()
        };
}