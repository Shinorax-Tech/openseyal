using Seyal.Domain.Constants;
using Seyal.Domain.Enums;

namespace Seyal.Features.Payroll.TaxDeclarations;

public class TaxInvestmentRequirementResponse
{
    public InvestmentType InvestmentType { get; set; }
    public SectionCategory SectionCategory { get; set; }
    public List<TaxFieldDefinition> Fields { get; set; } = [];
}

public class GetTaxInvestmentRequirementsEndpoint : EndpointWithoutRequest<List<TaxInvestmentRequirementResponse>>
{
    public override void Configure()
    {
        Get("form-requirements");
        Group<TaxDeclarationGroup>();
        AllowAnonymous(); // Required globally for UI mapping
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var response = Enum.GetValues<InvestmentType>()
                           .Select(type => new TaxInvestmentRequirementResponse
                           {
                               InvestmentType = type,
                               SectionCategory = TaxDeclarationMetadataRegistry.GetSection(type),
                               Fields = TaxDeclarationMetadataRegistry.GetRequirements(type)
                           })
                           .ToList();

        await Send.OkAsync(response, ct);
    }
}