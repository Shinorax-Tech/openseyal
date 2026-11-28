using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Components.Reimbursements;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Reimbursements;

public class GetReimbursementComponentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetReimbursementComponent_ValidId_ReturnsExpectedPayload()
    {
        var componentId = Guid.Empty;
        var uniqueName = $"Fetch_Reimb_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId,
                DisplayName = uniqueName,
                ReimbursementType = ReimbursementType.ClubReimbursement,
                MaxLimit = 5000m,
                CarryForwardOption = CarryForwardOption.Monthly,
                Status = ComponentStatus.Active
            };
            db.ReimbursementComponents.Add(component);
            await db.SaveChangesAsync();
            componentId = component.Id;
        });

        var req = new GetReimbursementComponentRequest { Id = componentId };
        var client = CreateClient();

        var (rsp, res) =
            await client
                .GETAsync<GetReimbursementComponentEndpoint, GetReimbursementComponentRequest,
                    ReimbursementComponentResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(componentId);
        res.DisplayName.ShouldBe(uniqueName);
        res.ReimbursementType.ShouldBe(ReimbursementType.ClubReimbursement);
        res.MaxLimit.ShouldBe(5000m);
    }

    [Fact]
    public async Task GetReimbursementComponent_InvalidId_ReturnsNotFound()
    {
        var req = new GetReimbursementComponentRequest { Id = Guid.NewGuid() };
        var client = CreateClient();

        var (rsp, _) =
            await client
                .GETAsync<GetReimbursementComponentEndpoint, GetReimbursementComponentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}