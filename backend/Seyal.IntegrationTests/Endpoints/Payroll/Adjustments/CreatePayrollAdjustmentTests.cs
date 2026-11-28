using System.Net;
using System.Text.Json;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Adjustments;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Adjustments;

public class CreatePayrollAdjustmentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(false), InlineData(true)]
    public async Task CreatePayrollAdjustment_RejectsFinalizedPeriods(bool finalized)
    {
        var componentId = Guid.Empty;
        var customEmpId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                OrganizationId = DefaultOrganizationId,
                Id = Guid.NewGuid(), Email = $"c_adj_{Guid.NewGuid():N}@test.com", ClerkId = Guid.NewGuid().ToString()
            };
            db.Users.Add(user);
            db.Employees.Add(
                new()
                {
                    Id = customEmpId,
                    OrganizationId = DefaultOrganizationId,
                    UserId = user.Id,
                    Status = EmployeeStatus.Active,
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                        }
                    ]
                });

            var component = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = $"Bonus_{Guid.NewGuid():N}",
                EarningType = EarningType.Bonus,
                Status = ComponentStatus.Active
            };
            db.EarningComponents.Add(component);

            if (finalized)
            {
                db.PaySlips.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EmployeeId = customEmpId,
                        Salary = new()
                        {
                            OrganizationId = DefaultOrganizationId, EmployeeId = customEmpId,
                            EffectiveFrom = new(2025, 1, 1)
                        },
                        Status = PayslipStatus.Generated, PayPeriodStart = new(2025, 4, 15),
                        PayPeriodEnd = new(2025, 5, 15)
                    });
            }

            await db.SaveChangesAsync();

            componentId = component.Id;
        });

        var req = new CreatePayrollAdjustmentRequest
        {
            EmployeeId = customEmpId,
            ComponentId = componentId,
            AdjustmentType = PayslipLineItemType.Earning,
            Amount = 5000m,
            Reason = "Performance Bonus",
            PayPeriodStart = new(2025, 4, 1),
            AttributionDate = new(2025, 4, 30), PayPeriodEnd = new(2025, 4, 30)
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<CreatePayrollAdjustmentEndpoint, CreatePayrollAdjustmentRequest,
                    PayrollAdjustmentResponse>(req);

        if (finalized)
        {
            rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await rsp.Content.ReadAsStringAsync()).ShouldContain("finalized payroll run");

            return;
        }

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.Amount.ShouldBe(req.Amount);
        res.IsLocked.ShouldBeFalse();
        res.AttributionDate.ShouldBe(req.AttributionDate);
        res.ComponentId.ShouldBe(req.ComponentId);
        res.ComponentName.ShouldNotBeNullOrWhiteSpace();
        res.BranchName.ShouldNotBeNullOrWhiteSpace();
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag!.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        rsp.Headers.Location.ShouldNotBeNull();
        var (detailHttp, detail) =
            await client.GETAsync<GetPayrollAdjustmentEndpoint, GetPayrollAdjustmentRequest, PayrollAdjustmentResponse>(
                new() { Id = res.Id });
        detailHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonSerializer.Serialize(res).ShouldBe(JsonSerializer.Serialize(detail));

        var adjustment = await FindEntityAsync<PayrollAdjustment>(res.Id);
        adjustment.ShouldNotBeNull();
        adjustment.Amount.ShouldBe(5000m);
        adjustment.Reason.ShouldBe("Performance Bonus");
    }

    [Fact]
    public async Task CreatePayrollAdjustment_InvalidComponent_ReturnsBadRequest()
    {
        var req = new CreatePayrollAdjustmentRequest
        {
            EmployeeId = DefaultEmployeeId,
            ComponentId = Guid.NewGuid(), // Fake ID
            AdjustmentType = PayslipLineItemType.Earning,
            Amount = 1000m,
            Reason = "Invalid Test",
            PayPeriodStart = new(2025, 4, 1),
            AttributionDate = new(2025, 4, 30), PayPeriodEnd = new(2025, 4, 30)
        };

        var client = CreateIdempotentClient();

        var (rsp, _) =
            await client.POSTAsync<CreatePayrollAdjustmentEndpoint, CreatePayrollAdjustmentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Active earning component not found.");
    }
}