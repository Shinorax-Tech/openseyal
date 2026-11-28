namespace Seyal.Domain.Entities;

public class BankDetail : BaseEntity, ICanSoftDelete
{
    public Guid EmployeeId { get; set; }

    public string BankName { get; set; } = string.Empty;
    public string AccountNumber { get; set; } = string.Empty;

    public string BankRoutingCode { get; set; } = string.Empty;
    public string NationalTaxId { get; set; } = string.Empty;

    // Temporal support for tracking history without mutating older payslips
    public DateOnly EffectiveFrom { get; set; } = DateOnly.MinValue;
    public DateOnly? EffectiveTo { get; set; }

    public Organization Organization { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
}