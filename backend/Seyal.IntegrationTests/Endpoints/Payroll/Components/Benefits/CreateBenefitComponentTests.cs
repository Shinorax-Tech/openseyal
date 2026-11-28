using System.Net;
using System.Text.Json;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Components.Benefits;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Benefits;

public class CreateBenefitComponentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task CreateBenefitComponent_ValidRequest_Succeeds()
    {
        var req = new CreateBenefitComponentRequest
        {
            BenefitName = $"VPF Benefit_{Guid.NewGuid():N}",
            BenefitPlan = BenefitPlan.Vpf,
            BenefitCategory = BenefitCategory.OtherNonTaxableBenefit,
            IsPreTax = true,
            IsOneTime = false,
            IsProRata = false,
            IsSuperannuationBenefit = true,
            IsIncludedInCtc = true,
            IsIncludedInSalaryStructure = true,
            TaxExemptionSubType = TaxExemptionSubType.Vpf,
            TaxExemptSection = TaxExemptSection.Section80C,
            CanAllowEmployerContribution = true,
            CanAllowEmployeeContribution = true,
            Status = ComponentStatus.Active
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<CreateBenefitComponentEndpoint, CreateBenefitComponentRequest,
                    BenefitComponentResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag!.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        rsp.Headers.Location.ShouldNotBeNull();
        var (detailHttp, detail) =
            await client.GETAsync<GetBenefitComponentEndpoint, GetBenefitComponentRequest, BenefitComponentResponse>(
                new() { Id = res.Id });
        detailHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonSerializer.Serialize(res).ShouldBe(JsonSerializer.Serialize(detail));

        var component = await FindEntityAsync<BenefitComponent>(res.Id);
        component.ShouldNotBeNull();
        component.BenefitName.ShouldBe(req.BenefitName);
        component.BenefitPlan.ShouldBe(BenefitPlan.Vpf);
    }

    [Fact]
    public async Task CreateBenefitComponent_DuplicateName_ReturnsConflict()
    {
        var duplicateName = $"Dup_Ben_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            db.BenefitComponents.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    BenefitName = duplicateName,
                    BenefitPlan = BenefitPlan.Nps,
                    BenefitCategory = BenefitCategory.Nps,
                    Status = ComponentStatus.Active
                });
            await db.SaveChangesAsync();
        });

        var req = new CreateBenefitComponentRequest
        {
            BenefitName = duplicateName,
            BenefitPlan = BenefitPlan.OtherNonTaxableBenefit,
            Status = ComponentStatus.Active
        };

        var client = CreateIdempotentClient();

        var (rsp, _) =
            await client.POSTAsync<CreateBenefitComponentEndpoint, CreateBenefitComponentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("already exists");
    }
}