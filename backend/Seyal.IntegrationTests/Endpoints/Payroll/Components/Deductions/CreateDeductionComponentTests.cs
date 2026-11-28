using System.Net;
using System.Text.Json;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Components.Deductions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Deductions;

public class CreateDeductionComponentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task CreateDeductionComponent_ValidRequest_Succeeds()
    {
        var req = new CreateDeductionComponentRequest
        {
            DeductionName = $"Tax Ded_{Guid.NewGuid():N}",
            DeductionType = DeductionType.Custom,
            IsRecurring = true,
            IsPreTax = false,
            Status = ComponentStatus.Active
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<CreateDeductionComponentEndpoint, CreateDeductionComponentRequest,
                    DeductionComponentResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.IsUserConfigurable.ShouldBeTrue();
        res.DeductionName.ShouldBe(req.DeductionName);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag!.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        rsp.Headers.Location.ShouldNotBeNull();
        var (detailHttp, detail) =
            await client
                .GETAsync<GetDeductionComponentEndpoint, GetDeductionComponentRequest, DeductionComponentResponse>(
                    new() { Id = res.Id });
        detailHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonSerializer.Serialize(res).ShouldBe(JsonSerializer.Serialize(detail));

        var component = await FindEntityAsync<DeductionComponent>(res.Id);
        component.ShouldNotBeNull();
        component.DeductionName.ShouldBe(req.DeductionName);
        component.DeductionType.ShouldBe(DeductionType.Custom);
        component.IsUserConfigurable.ShouldBeTrue(); // Should default to true
    }

    [Fact]
    public async Task CreateDeductionComponent_DuplicateName_ReturnsConflict()
    {
        var duplicateName = $"Dup_Ded_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            db.DeductionComponents.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    DeductionName = duplicateName,
                    DeductionType = DeductionType.Custom,
                    IsUserConfigurable = true,
                    Status = ComponentStatus.Active
                });
            await db.SaveChangesAsync();
        });

        var req = new CreateDeductionComponentRequest
        {
            DeductionName = duplicateName,
            DeductionType = DeductionType.Notice,
            Status = ComponentStatus.Active
        };

        var client = CreateIdempotentClient();

        var (rsp, _) =
            await client
                .POSTAsync<CreateDeductionComponentEndpoint, CreateDeductionComponentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("already exists");
    }
}