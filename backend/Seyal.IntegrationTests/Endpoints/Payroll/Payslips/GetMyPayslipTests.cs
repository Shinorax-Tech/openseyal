using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Payslips;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Payslips;

public class GetMyPayslipTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetMyPayslip_FinalizedPayslip_Succeeds()
    {
        var payslipId = Guid.Empty;
        var customUserId = Guid.NewGuid();
        var customEmpId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            db.Users.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    Id = customUserId, Email = $"my_slip_{customUserId:N}@test.com", ClerkId = customUserId.ToString()
                });
            db.Employees.Add(
                new()
                {
                    Id = customEmpId,
                    OrganizationId = DefaultOrganizationId,
                    UserId = customUserId,
                    Status = EmployeeStatus.Active,
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                        }
                    ]
                });

            var salary = new Salary
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = customEmpId, EffectiveFrom = new(2025, 1, 1),
                AnnualCtc = 60000m
            };
            db.Salaries.Add(salary);

            var payslip = new PaySlip
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = customEmpId, SalaryId = salary.Id,
                Status = PayslipStatus.Generated, PayPeriodStart = new(2025, 2, 1),
                PayPeriodEnd = new(2025, 2, 28),
                GrossPay = 5000m, TotalDeductions = 500m, NetPay = 4500m
            };
            db.PaySlips.Add(payslip);

            db.PaySlipLineItems.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, PaySlipId = payslip.Id, ComponentName = "Basic",
                    ComponentType = PayslipLineItemType.Earning, Amount = 5000m, YtdAmount = 10000m
                });

            await db.SaveChangesAsync();
            payslipId = payslip.Id;
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-UserId", customUserId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OrganizationId", DefaultOrganizationId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", customEmpId.ToString());
        });

        var req = new GetMyPayslipRequest { Id = payslipId };
        var (rsp, res) = await client.GETAsync<GetMyPayslipEndpoint, GetMyPayslipRequest, PayslipResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(payslipId);
        res.EmployeeId.ShouldBe(customEmpId);
        res.Status.ShouldBe(PayslipStatus.Generated);
        res.GrossPay.ShouldBe(5000m);

        // Assert Line Items
        res.LineItems.ShouldNotBeNull();
        res.LineItems.Count.ShouldBe(1);
        res.LineItems.First().ComponentName.ShouldBe("Basic");
    }

    [Fact]
    public async Task GetMyPayslip_DraftPayslip_ReturnsForbidden()
    {
        var payslipId = Guid.Empty;
        var customUserId = Guid.NewGuid();
        var customEmpId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            db.Users.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    Id = customUserId, Email = $"my_slip_draft_{customUserId:N}@test.com",
                    ClerkId = customUserId.ToString()
                });
            db.Employees.Add(
                new()
                {
                    Id = customEmpId,
                    OrganizationId = DefaultOrganizationId,
                    UserId = customUserId,
                    Status = EmployeeStatus.Active,
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                        }
                    ]
                });

            var salary = new Salary
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = customEmpId, EffectiveFrom = new(2025, 1, 1),
                AnnualCtc = 60000m
            };
            db.Salaries.Add(salary);

            var payslip = new PaySlip
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = customEmpId, SalaryId = salary.Id,
                Status = PayslipStatus.Draft, PayPeriodStart = new(2025, 3, 1),
                PayPeriodEnd = new(2025, 3, 31)
            };
            db.PaySlips.Add(payslip);
            await db.SaveChangesAsync();

            payslipId = payslip.Id;
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-UserId", customUserId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OrganizationId", DefaultOrganizationId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", customEmpId.ToString());
        });

        var req = new GetMyPayslipRequest { Id = payslipId };
        var (rsp, _) = await client.GETAsync<GetMyPayslipEndpoint, GetMyPayslipRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}