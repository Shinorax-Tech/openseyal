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

public class GetPayslipsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetPayslips_Filtering_Succeeds()
    {
        var targetPeriodStart = new DateOnly(2025, 6, 1);
        var customEmpId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var branch = await db.Branches.SingleAsync(b => b.Id == DefaultBranchId);
            branch.Currency = CurrencyCode.INR;
            var user = new User
            {
                OrganizationId = DefaultOrganizationId,
                Id = Guid.NewGuid(), Email = $"gl_slip_{Guid.NewGuid():N}@test.com", ClerkId = Guid.NewGuid().ToString()
            };
            db.Users.Add(user);
            db.Employees.Add(
                new()
                {
                    Id = customEmpId,
                    OrganizationId = DefaultOrganizationId,
                    UserId = user.Id,
                    EmployeeCode = "EMP-PSL-001",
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

            await db.PaySlips.AddRangeAsync(
                new PaySlip
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = customEmpId, SalaryId = salary.Id,
                    Status = PayslipStatus.Draft, PayPeriodStart = targetPeriodStart,
                    PayPeriodEnd = new(2025, 6, 30)
                },
                new PaySlip
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = customEmpId, SalaryId = salary.Id,
                    Status = PayslipStatus.Draft, PayPeriodStart = new(2025, 7, 1),
                    PayPeriodEnd = new(2025, 7, 31)
                },
                new PaySlip
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = customEmpId, SalaryId = salary.Id,
                    Status = PayslipStatus.Paid, PayPeriodStart = targetPeriodStart,
                    PayPeriodEnd = new(2025, 6, 30)
                });

            await db.SaveChangesAsync();
        });

        var req = new GetPayslipsRequest
        {
            Filter = $"Status=Draft,PayPeriodStart={targetPeriodStart:yyyy-MM-dd}"
        };

        var client = CreateClient();
        var (rsp, res) = await client.GETAsync<GetPayslipsEndpoint, GetPayslipsRequest, Paging<PayslipResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.ShouldAllBe(p => p.Currency == CurrencyCode.INR);
        res.Data.Count().ShouldBe(1);

        var slip = res.Data.First();
        slip.Status.ShouldBe(PayslipStatus.Draft);
        slip.PayPeriodStart.ShouldBe(targetPeriodStart);
        slip.EmployeeCode.ShouldBe("EMP-PSL-001");

        // Assert List View Optimization (heavy JSON/relations should not be hydrated)
        slip.LineItems.ShouldBeNull();
    }

    [Fact]
    public async Task GetPayslips_FilteringByEmployeeCode_Succeeds()
    {
        var targetPeriodStart = new DateOnly(2025, 8, 1);
        var customEmpId1 = Guid.NewGuid();
        var customEmpId2 = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var u1 = new User
            {
                OrganizationId = DefaultOrganizationId, Id = Guid.NewGuid(), Email = $"ps1_{Guid.NewGuid():N}@t.com",
                ClerkId = Guid.NewGuid().ToString()
            };
            var u2 = new User
            {
                OrganizationId = DefaultOrganizationId, Id = Guid.NewGuid(), Email = $"ps2_{Guid.NewGuid():N}@t.com",
                ClerkId = Guid.NewGuid().ToString()
            };
            db.Users.AddRange(u1, u2);

            var e1 = new Employee
            {
                Id = customEmpId1,
                OrganizationId = DefaultOrganizationId,
                UserId = u1.Id,
                EmployeeCode = "EMP-MATCH-10",
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            var e2 = new Employee
            {
                Id = customEmpId2,
                OrganizationId = DefaultOrganizationId,
                UserId = u2.Id,
                EmployeeCode = "EMP-OTHER-20",
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.AddRange(e1, e2);

            var s1 = new Salary
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = customEmpId1, EffectiveFrom = new(2025, 1, 1),
                AnnualCtc = 50000m
            };
            var s2 = new Salary
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = customEmpId2, EffectiveFrom = new(2025, 1, 1),
                AnnualCtc = 50000m
            };
            db.Salaries.AddRange(s1, s2);

            db.PaySlips.AddRange(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = customEmpId1, SalaryId = s1.Id,
                    Status = PayslipStatus.Generated, PayPeriodStart = targetPeriodStart,
                    PayPeriodEnd = new(2025, 8, 31)
                },
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = customEmpId2, SalaryId = s2.Id,
                    Status = PayslipStatus.Generated, PayPeriodStart = targetPeriodStart,
                    PayPeriodEnd = new(2025, 8, 31)
                });

            await db.SaveChangesAsync();
        });

        var client = CreateClient();
        var req = new GetPayslipsRequest { Filter = "EmployeeCode=EMP-MATCH-10" };
        var (rsp, res) = await client.GETAsync<GetPayslipsEndpoint, GetPayslipsRequest, Paging<PayslipResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);
        res.Data.First().EmployeeCode.ShouldBe("EMP-MATCH-10");
        res.Data.First().EmployeeId.ShouldBe(customEmpId1);
    }
}