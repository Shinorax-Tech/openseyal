using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.SalaryRevisions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.SalaryRevisions;

public class CreateSalaryRevisionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task CreateSalaryRevision_ValidData_Succeeds()
    {
        var componentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = $"Basic_{Guid.NewGuid():N}",
                EarningType = EarningType.Basic, Status = ComponentStatus.Active
            };
            db.EarningComponents.Add(component);

            // Current active salary
            db.Salaries.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    EffectiveFrom = new(2024, 1, 1), AnnualCtc = 100000m
                });
            await db.SaveChangesAsync();

            componentId = component.Id;
        });

        var req = new CreateSalaryRevisionRequest
        {
            EmployeeId = DefaultEmployeeId,
            EffectiveFrom = new(2025, 1, 1),
            PayoutMonth = new(2025, 1, 31),
            RevisedCtc = 120000m,
            Components =
            [
                new()
                {
                    ComponentId = componentId,
                    ComponentType = PayslipLineItemType.Earning,
                    CalculationType = ComponentValueType.FlatAmount,
                    Value = 50000m
                }
            ]
        };

        var client = CreateIdempotentClient();
        var (rsp, res) =
            await client
                .POSTAsync<CreateSalaryRevisionEndpoint, CreateSalaryRevisionRequest, SalaryRevisionResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.PreviousCtc.ShouldBe(100000m);
        res.RevisedCtc.ShouldBe(120000m);
        res.ChangeInPercentage.ShouldBe(20.00m);
        res.RevisionStatus.ShouldBe(RevisionStatus.Pending);

        var revision = await FindEntityAsync<SalaryRevision>(res.Id);
        revision.ShouldNotBeNull();
        revision.Components.Count.ShouldBe(1);
    }

    [Theory, InlineData(PayslipLineItemType.Deduction, ComponentValueType.Percentage),
     InlineData(PayslipLineItemType.Benefit, ComponentValueType.FlatAmount)]
    public async Task CreateSalaryRevision_UnsupportedComponent_ReturnsBadRequest(PayslipLineItemType componentType,
        ComponentValueType calculationType)
    {
        var (response, _) = await CreateIdempotentClient()
                                .POSTAsync<CreateSalaryRevisionEndpoint, CreateSalaryRevisionRequest, EmptyResponse>(
                                    new()
                                    {
                                        EmployeeId = DefaultEmployeeId,
                                        EffectiveFrom = new(2025, 6, 1),
                                        PayoutMonth = new(2025, 6, 1),
                                        RevisedCtc = 120000m,
                                        Components =
                                        [
                                            new()
                                            {
                                                ComponentId = Guid.NewGuid(), ComponentType = componentType,
                                                CalculationType = calculationType, Value = 5m
                                            }
                                        ]
                                    });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldContain("Use earnings or flat-amount deductions");
    }

    [Fact]
    public async Task CreateSalaryRevision_InvalidComponents_ReturnsBadRequest()
    {
        var req = new CreateSalaryRevisionRequest
        {
            EmployeeId = DefaultEmployeeId,
            EffectiveFrom = new(2025, 1, 1),
            PayoutMonth = new(2025, 1, 31),
            RevisedCtc = 120000m,
            Components =
            [
                new()
                {
                    ComponentId = Guid.NewGuid(), // Fake ID
                    ComponentType = PayslipLineItemType.Earning,
                    CalculationType = ComponentValueType.FlatAmount,
                    Value = 50000m
                }
            ]
        };

        var client = CreateIdempotentClient();
        var (rsp, _) =
            await client.POSTAsync<CreateSalaryRevisionEndpoint, CreateSalaryRevisionRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("One or more components are invalid or do not exist");
    }

    [Theory, InlineData(5), InlineData(6)]
    public async Task CreateSalaryRevision_EffectiveDateOnOrBeforeActiveSalaryStart_ReturnsBadRequest(int month)
    {
        var componentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = $"Basic_{Guid.NewGuid():N}",
                EarningType = EarningType.Basic, Status = ComponentStatus.Active
            };
            db.EarningComponents.Add(component);

            // Current active salary starts on 2025-06-01
            db.Salaries.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    EffectiveFrom = new(2025, 6, 1), AnnualCtc = 100000m
                });
            await db.SaveChangesAsync();
            componentId = component.Id;
        });

        var req = new CreateSalaryRevisionRequest
        {
            EmployeeId = DefaultEmployeeId,
            EffectiveFrom = new(2025, month, 1),
            PayoutMonth = new(2025, month, DateTime.DaysInMonth(2025, month)),
            RevisedCtc = 120000m,
            Components =
            [
                new()
                {
                    ComponentId = componentId, ComponentType = PayslipLineItemType.Earning,
                    CalculationType = ComponentValueType.FlatAmount, Value = 50000m
                }
            ]
        };

        var client = CreateIdempotentClient();
        var (rsp, _) =
            await client.POSTAsync<CreateSalaryRevisionEndpoint, CreateSalaryRevisionRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("EffectiveFrom must be later than the current active salary");
    }
}