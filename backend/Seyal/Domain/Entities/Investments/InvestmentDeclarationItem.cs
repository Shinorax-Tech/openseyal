using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Investments;

public class InvestmentDeclarationItem : BaseEntity, ICanSoftDelete
{
    public Guid InvestmentDeclarationId { get; set; }
    public SectionCategory SectionCategory { get; set; }
    public InvestmentType InvestmentType { get; set; }
    public decimal DeclaredAmount { get; set; }
    public decimal ApprovedAmount { get; set; }
    public Guid? ProofFileId { get; set; }

    // Captures dynamic metadata required by the Income Tax Dept (e.g. Lender PAN, Policy No)
    public Dictionary<string, string> AdditionalDetails { get; set; } = new();

    public InvestmentDeclaration InvestmentDeclaration { get; set; } = null!;
    public File? ProofFile { get; set; }
    public DateTime? DeletedAt { get; set; }
}