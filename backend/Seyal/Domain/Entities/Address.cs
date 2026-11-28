namespace Seyal.Domain.Entities;

public class Address : BaseEntity, ICanSoftDelete
{
    // Foreign Keys
    public Guid? EmployeeId { get; set; }
    public Guid? OrganizationId { get; set; }
    public Guid? BranchId { get; set; }

    public string AddressLine { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string Zip { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;

    public double? Lat { get; set; }
    public double? Long { get; set; }

    // Navigations
    public Organization? Organization { get; set; }
    public Employee? Employee { get; set; }
    public Branch? Branch { get; set; }
    public DateTime? DeletedAt { get; set; }
}