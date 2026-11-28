using System.Linq.Expressions;
using Seyal.Domain.Entities;

namespace Seyal.Features.CoreHR.Designations;

[ApiResource("Designations")]
public class DesignationResponse
{
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public Guid DepartmentId { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public Guid? ParentDesignationId { get; set; }
    public string? ParentDesignationTitle { get; set; }
    public int Level { get; set; }

    [ApiField(Filterable = false, Sortable = false)]
    public string? ProfileImageUrl { get; set; }

    [ApiField(Ignore = true)]
    public string? ProfileImageConcurrencyToken { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;

    [ApiField(Ignore = true)]
    public List<DesignationResponse> SubDesignations { get; set; } = [];

    public static Expression<Func<Designation, DesignationResponse>> Projection(string cdnPrefix)
        => d => new()
        {
            DeletedAt = d.DeletedAt,
            Id = d.Id,
            DepartmentId = d.DepartmentId,
            DepartmentName = d.Department.Name,
            BranchId = d.Department.BranchId,
            BranchName = d.Department.Branch.Name,
            Title = d.Title,
            ParentDesignationId = d.ParentDesignationId,
            ParentDesignationTitle = d.ParentDesignation != null
                                         ? d.ParentDesignation.Title
                                         : null,
            Level = 0,
            ProfileImageUrl = d.ProfileImage != null ? cdnPrefix + d.ProfileImage.ObjectKey : null,
            ProfileImageConcurrencyToken =
                d.ProfileImage != null ? d.ProfileImage.xmin.ToString() : null,
            ConcurrencyToken = d.xmin.ToString()
        };
}