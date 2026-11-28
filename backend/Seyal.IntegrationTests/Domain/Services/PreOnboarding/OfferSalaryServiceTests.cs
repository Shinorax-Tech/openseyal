using System.Net;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.PreOnboarding;
using Seyal.IntegrationTests.Endpoints.CoreHR.PreOnboarding;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services.PreOnboarding;

public class OfferSalaryServiceTests(SeyalAppFixture app) : PreOnboardingTestBase(app)
{
    [Fact]
    public async Task FormulaDependenciesCalculateInOrder_AndSentSnapshotSurvivesConfigurationEdits()
    {
        var input = await CandidateInputAsync();
        var hra = await ExecuteDbContextAsync(async db =>
        {
            var config = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = "Housing", EarningType = EarningType.Hra,
                ValueType = ComponentValueType.Percentage, IsIncludedInCtc = true, Status = ComponentStatus.Active,
                IsFormulaBasedCalculationSupported = true, FormulaBasedOn = ["earning_basic_amount"],
                CalculationFormula = "earning_basic_amount * 2 / 3"
            };
            db.EarningComponents.Add(config);
            await db.SaveChangesAsync();

            return config.Id;
        });
        input.SalaryComponents =
        [
            new(hra, PayslipLineItemType.Earning, ComponentValueType.Percentage, 0),
            input.SalaryComponents.Single() with { Value = 60000 }
        ];
        var c = await PostAsync<CandidateDetailResponse>("candidates", input, status: HttpStatusCode.Created);
        c.SalaryBreakdown.Lines.Single(x => x.ComponentId == hra).Monthly.ShouldBe(40000);
        c.SalaryBreakdown.MonthlyGross.ShouldBe(100000);
        c = await ActionAsync(c, "send-offer");
        await ExecuteDbContextAsync(async db =>
        {
            var row = await db.EarningComponents.SingleAsync(x => x.Id == hra);
            row.CalculationFormula = "0";
            row.DisplayName = "Changed";
            await db.SaveChangesAsync();
        });
        c = await GetAsync(c.Id);
        c.SalaryBreakdown.Lines.Single(x => x.ComponentId == hra).Name.ShouldBe("Housing");
        c.SalaryBreakdown.Lines.Single(x => x.ComponentId == hra).Monthly.ShouldBe(40000);
    }

    [Fact]
    public async Task MultipleCustomAllowancesUseDistinctGraphNodes()
    {
        var input = await CandidateInputAsync();
        var ids = await ExecuteDbContextAsync(async db =>
        {
            var configs = new[] { "Travel", "Special" }.Select(name => new EarningComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = name, EarningType = EarningType.Custom,
                IsIncludedInCtc = true, Status = ComponentStatus.Active
            }).ToArray();
            db.EarningComponents.AddRange(configs);
            await db.SaveChangesAsync();

            return configs.Select(x => x.Id).ToArray();
        });
        input.SalaryComponents =
        [
            input.SalaryComponents.Single() with { Value = 60000 },
            new(ids[0], PayslipLineItemType.Earning, ComponentValueType.FlatAmount, 20000),
            new(ids[1], PayslipLineItemType.Earning, ComponentValueType.FlatAmount, 20000)
        ];
        var c = await PostAsync<CandidateDetailResponse>("candidates", input, status: HttpStatusCode.Created);
        c.SalaryBreakdown.Lines.Count.ShouldBe(3);
        c.SalaryBreakdown.MonthlyGross.ShouldBe(100000);
    }
}