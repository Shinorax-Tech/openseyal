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

public class GetMyPayslipsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetMyPayslips_ReturnsOnlyOwnFinalizedPayslips()
    {
        var activeUserId = Guid.NewGuid();
        var activeEmpId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var otherEmpId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var branch = await db.Branches.SingleAsync(b => b.Id == DefaultBranchId);
            branch.Currency = CurrencyCode.INR;
            db.Users.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    Id = activeUserId, Email = $"my_slips1_{activeUserId:N}@test.com", ClerkId = activeUserId.ToString()
                });
            db.Employees.Add(
                new()
                {
                    Id = activeEmpId,
                    OrganizationId = DefaultOrganizationId,
                    UserId = activeUserId,
                    Status = EmployeeStatus.Active,
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                        }
                    ]
                });

            db.Users.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    Id = otherUserId, Email = $"my_slips2_{otherUserId:N}@test.com", ClerkId = otherUserId.ToString()
                });
            db.Employees.Add(
                new()
                {
                    Id = otherEmpId,
                    OrganizationId = DefaultOrganizationId,
                    UserId = otherUserId,
                    Status = EmployeeStatus.Active,
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                        }
                    ]
                });

            var activeSalary = new Salary
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = activeEmpId, EffectiveFrom = new(2025, 1, 1),
                AnnualCtc = 60000m
            };
            var otherSalary = new Salary
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = otherEmpId, EffectiveFrom = new(2025, 1, 1),
                AnnualCtc = 60000m
            };
            await db.Salaries.AddRangeAsync(activeSalary, otherSalary);

            await db.PaySlips.AddRangeAsync(

                // Active Employee Slips
                new PaySlip
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = activeEmpId, SalaryId = activeSalary.Id,
                    Status = PayslipStatus.Draft, PayPeriodStart = new(2025, 1, 1),
                    PayPeriodEnd = new(2025, 1, 31)
                },
                new PaySlip
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = activeEmpId, SalaryId = activeSalary.Id,
                    Status = PayslipStatus.Generated, PayPeriodStart = new(2025, 2, 1),
                    PayPeriodEnd = new(2025, 2, 28)
                },
                new PaySlip
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = activeEmpId, SalaryId = activeSalary.Id,
                    Status = PayslipStatus.Paid, PayPeriodStart = new(2025, 3, 1),
                    PayPeriodEnd = new(2025, 3, 31)
                },

                // Other Employee Slip
                new PaySlip
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = otherEmpId, SalaryId = otherSalary.Id,
                    Status = PayslipStatus.Paid, PayPeriodStart = new(2025, 3, 1),
                    PayPeriodEnd = new(2025, 3, 31)
                });

            await db.SaveChangesAsync();
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-UserId", activeUserId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OrganizationId", DefaultOrganizationId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", activeEmpId.ToString());
        });

        var req = new GetMyPayslipsRequest();
        var (rsp, res) =
            await client.GETAsync<GetMyPayslipsEndpoint, GetMyPayslipsRequest, Paging<PayslipResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.ShouldAllBe(p => p.Currency == CurrencyCode.INR);

        // Should return Generated and Paid, but NOT Draft, and NOT the other employee's slip
        res.Data.Count().ShouldBe(2);
        res.Data.All(p => p.EmployeeId == activeEmpId).ShouldBeTrue();
        res.Data.Any(p => p.Status == PayslipStatus.Draft).ShouldBeFalse();
        res.Data.Any(p => p.Status == PayslipStatus.Generated).ShouldBeTrue();
        res.Data.Any(p => p.Status == PayslipStatus.Paid).ShouldBeTrue();
    }
}