namespace Seyal.Domain.Entities.Statutory;

public class ProfessionalTaxSlab : BaseEntity, ICanSoftDelete
{
    public Guid ProfessionalTaxConfigurationId { get; set; }
    public decimal StartAmount { get; set; }
    public decimal EndAmount { get; set; }
    public decimal PayAmount { get; set; }
    public bool IsFemaleExempted { get; set; }
    public string[] DeductionMonths { get; set; } = [];
    public ProfessionalTaxConfiguration ProfessionalTaxConfiguration { get; set; } = null!;
    public DateTime? DeletedAt { get; set; }
}