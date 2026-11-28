using System.Net;
using System.Text.Json;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Components.Reimbursements;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Reimbursements;

public class CreateReimbursementComponentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task CreateReimbursementComponent_ValidRequest_Succeeds()
    {
        var req = new CreateReimbursementComponentRequest
        {
            DisplayName = $"Medical claim_{Guid.NewGuid():N}",
            ReimbursementType = ReimbursementType.MedicalReimbursement,
            MaxLimit = 15000m,
            CarryForwardOption = CarryForwardOption.YearEnd,
            IsIncludedInCtc = true,
            IsIncludedInSalaryStructure = true,
            IsFbpComponent = true,
            IsOptIn = false,
            Status = ComponentStatus.Active
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<CreateReimbursementComponentEndpoint, CreateReimbursementComponentRequest,
                    ReimbursementComponentResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag!.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        rsp.Headers.Location.ShouldNotBeNull();
        var (detailHttp, detail) =
            await client
                .GETAsync<GetReimbursementComponentEndpoint, GetReimbursementComponentRequest,
                    ReimbursementComponentResponse>(new() { Id = res.Id });
        detailHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonSerializer.Serialize(res).ShouldBe(JsonSerializer.Serialize(detail));

        var component = await FindEntityAsync<ReimbursementComponent>(res.Id);
        component.ShouldNotBeNull();
        component.DisplayName.ShouldBe(req.DisplayName);
        component.ReimbursementType.ShouldBe(ReimbursementType.MedicalReimbursement);
        component.MaxLimit.ShouldBe(15000m);
    }

    [Fact]
    public async Task CreateReimbursementComponent_DuplicateName_ReturnsConflict()
    {
        var duplicateName = $"Dup_Reimb_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            db.ReimbursementComponents.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    DisplayName = duplicateName,
                    ReimbursementType = ReimbursementType.FuelReimbursement,
                    Status = ComponentStatus.Active
                });
            await db.SaveChangesAsync();
        });

        var req = new CreateReimbursementComponentRequest
        {
            DisplayName = duplicateName,
            ReimbursementType = ReimbursementType.MedicalReimbursement,
            Status = ComponentStatus.Active
        };

        var client = CreateIdempotentClient();

        var (rsp, _) =
            await client
                .POSTAsync<CreateReimbursementComponentEndpoint, CreateReimbursementComponentRequest,
                    EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("already exists");
    }
}