using System.Net;
using System.Text.Json;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Components.Earnings;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Earnings;

public class CreateEarningComponentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task CreateEarningComponent_ValidRequest_Succeeds()
    {
        var req = new CreateEarningComponentRequest
        {
            DisplayName = $"Custom Bonus {Guid.NewGuid():N}",
            EarningType = EarningType.Bonus,
            ValueType = ComponentValueType.FlatAmount,
            IsFormulaBasedCalculationSupported = false,
            IsProRata = true,
            IsIncludedInCtc = true,
            IsIncludedInSalaryStructure = true,
            Status = ComponentStatus.Active,
            IsTaxable = true,
            ShowInPayslip = true,
            IsUserConfigurable = true
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<CreateEarningComponentEndpoint, CreateEarningComponentRequest,
                    EarningComponentResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag!.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        rsp.Headers.Location.ShouldNotBeNull();
        var (detailHttp, detail) =
            await client.GETAsync<GetEarningComponentEndpoint, GetEarningComponentRequest, EarningComponentResponse>(
                new() { Id = res.Id });
        detailHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonSerializer.Serialize(res).ShouldBe(JsonSerializer.Serialize(detail));

        var component = await FindEntityAsync<EarningComponent>(res.Id);
        component.ShouldNotBeNull();
        component.DisplayName.ShouldBe(req.DisplayName);
        component.EarningType.ShouldBe(EarningType.Bonus);
        component.IsUserConfigurable.ShouldBeTrue();
    }

    [Fact]
    public async Task CreateEarningComponent_DuplicateName_ReturnsConflict()
    {
        var duplicateName = $"Duplicate_Comp_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            db.EarningComponents.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    DisplayName = duplicateName,
                    EarningType = EarningType.Custom,
                    ValueType = ComponentValueType.FlatAmount,
                    Status = ComponentStatus.Active
                });
            await db.SaveChangesAsync();
        });

        var req = new CreateEarningComponentRequest
        {
            DisplayName = duplicateName,
            EarningType = EarningType.Bonus,
            ValueType = ComponentValueType.Percentage
        };

        var client = CreateIdempotentClient();

        var (rsp, _) =
            await client.POSTAsync<CreateEarningComponentEndpoint, CreateEarningComponentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("already exists");
    }
}