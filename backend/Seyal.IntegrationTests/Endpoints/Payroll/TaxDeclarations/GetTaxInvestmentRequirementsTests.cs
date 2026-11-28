using System.Net;
using FastEndpoints;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.TaxDeclarations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.TaxDeclarations;

public class GetTaxInvestmentRequirementsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetRequirements_IncludesASectionForEveryInvestmentType()
    {
        var (response, requirements) = await CreateClient()
                                           .GETAsync<GetTaxInvestmentRequirementsEndpoint,
                                               List<TaxInvestmentRequirementResponse>>();

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var byType = requirements.ToDictionary(q => q.InvestmentType);
        byType.Keys.Order().ShouldBe(Enum.GetValues<InvestmentType>().Order());
        byType[InvestmentType.Ppf].SectionCategory.ShouldBe(SectionCategory.Section80C);
        byType[InvestmentType.MediclaimSelf].SectionCategory.ShouldBe(SectionCategory.Section80D);
        byType[InvestmentType.RentReceiptsForHra].SectionCategory.ShouldBe(SectionCategory.Section10_13A);
        byType[InvestmentType.HouseRent80GG].SectionCategory.ShouldBe(SectionCategory.Section80Gg);
    }
}