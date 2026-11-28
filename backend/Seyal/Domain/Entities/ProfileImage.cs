using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities;

public class ProfileImage : BaseEntity, ICanSoftDelete
{
    public ImageType Type { get; set; } = ImageType.User;
    public string ObjectKey { get; set; } = string.Empty;

    public Guid? UserId { get; set; }
    public Guid? OrganizationId { get; set; }
    public Guid? EmployeeId { get; set; }
    public Guid? ContactId { get; set; }
    public Guid? DesignationId { get; set; }
    public Guid? DepartmentId { get; set; }

    public User? User { get; set; }
    public Organization? Organization { get; set; }
    public Employee? Employee { get; set; }
    public Designation? Designation { get; set; }
    public Department? Department { get; set; }
    public DateTime? DeletedAt { get; set; }
}