using System.Net;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Payslips;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Payslips;

public class GetPayslipTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(CurrencyCode.INR), InlineData(CurrencyCode.USD), InlineData(null)]
    public async Task GetPayslip_WithGlobalPermissions_Succeeds(CurrencyCode? currency)
    {
        var payslipId = Guid.Empty;
        var customEmpId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var branch = await db.Branches.SingleAsync(b => b.Id == DefaultBranchId);
            branch.Currency = currency;
            var user = new User
            {
                OrganizationId = DefaultOrganizationId,
                Id = Guid.NewGuid(), Email = $"g_slip_{Guid.NewGuid():N}@test.com", ClerkId = Guid.NewGuid().ToString()
            };
            db.Users.Add(user);
            db.Employees.Add(
                new()
                {
                    Id = customEmpId,
                    OrganizationId = DefaultOrganizationId,
                    UserId = user.Id,
                    EmployeeCode = "EMP-PS-001",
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

            // Admins can fetch Draft slips
            var payslip = new PaySlip
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = customEmpId, SalaryId = salary.Id,
                Status = PayslipStatus.Draft, PayPeriodStart = new(2025, 4, 1),
                PayPeriodEnd = new(2025, 4, 30),
                GrossPay = 8000m, TotalDeductions = 1000m, NetPay = 7000m
            };
            db.PaySlips.Add(payslip);

            db.PaySlipLineItems.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, PaySlipId = payslip.Id, ComponentName = "Basic",
                    ComponentType = PayslipLineItemType.Earning, Amount = 8000m, YtdAmount = 16000m
                });

            await db.SaveChangesAsync();
            payslipId = payslip.Id;
        });

        var client = CreateClient(); // HR Admin Client

        var req = new GetPayslipRequest { Id = payslipId };
        var (rsp, res) = await client.GETAsync<GetPayslipEndpoint, GetPayslipRequest, PayslipResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Currency.ShouldBe(currency ?? CurrencyCode.XXX);
        res.Id.ShouldBe(payslipId);
        res.EmployeeId.ShouldBe(customEmpId);
        res.EmployeeCode.ShouldBe("EMP-PS-001");
        res.Status.ShouldBe(PayslipStatus.Draft);

        // Assert Line Items
        res.LineItems.ShouldNotBeNull();
        res.LineItems.Count.ShouldBe(1);
        res.LineItems.First().Amount.ShouldBe(8000m);

        var (listRsp, list) = await client.GETAsync<GetPayslipsEndpoint, GetPayslipsRequest, Paging<PayslipResponse>>(
                                  new() { Filter = $"Id={payslipId}" });
        listRsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        list.Count.ShouldBe(1);
        list.Data.Single().Currency.ShouldBe(currency ?? CurrencyCode.XXX);
        list.Data.Single().LineItems.ShouldBeNull();
        list.Data.Single().ConcurrencyToken.ShouldBe(res.ConcurrencyToken);
    }

    [Fact]
    public async Task GetPayslip_WithoutPermissions_ReturnsForbidden()
    {
        var payslipId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                OrganizationId = DefaultOrganizationId,
                Id = Guid.NewGuid(), Email = $"g_slip_f_{Guid.NewGuid():N}@test.com",
                ClerkId = Guid.NewGuid().ToString()
            };
            var emp = new Employee
            {
                Id = Guid.NewGuid(),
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
            };
            db.Users.Add(user);
            db.Employees.Add(emp);

            var salary = new Salary
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = emp.Id, EffectiveFrom = new(2025, 1, 1),
                AnnualCtc = 60000m
            };
            db.Salaries.Add(salary);

            var payslip = new PaySlip
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = emp.Id, SalaryId = salary.Id,
                Status = PayslipStatus.Generated, PayPeriodStart = new(2025, 5, 1),
                PayPeriodEnd = new(2025, 5, 31)
            };
            db.PaySlips.Add(payslip);
            await db.SaveChangesAsync();

            payslipId = payslip.Id;
        });

        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); });

        var req = new GetPayslipRequest { Id = payslipId };
        var (rsp, _) = await client.GETAsync<GetPayslipEndpoint, GetPayslipRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}