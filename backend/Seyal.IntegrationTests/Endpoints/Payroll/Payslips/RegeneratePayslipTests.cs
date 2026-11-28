using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.Payslips;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Payslips;

[Collection(nameof(PayrollArrearsTestCollection))]
public class RegeneratePayslipTests(SeyalAppFixture app) : PayrollArrearsTestBase(app)
{
    [Fact]
    public async Task RegeneratePayslip_Overtime_RecomputesWithoutDuplicateAdjustments()
    {
        var salaryId = await SeedOvertimeAsync();
        var slip = await ExecuteDbContextAsync(async db =>
        {
            var draft = new PaySlip
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, SalaryId = salaryId,
                Status = PayslipStatus.Draft, PayPeriodStart = ArrearsPeriodStart, PayPeriodEnd = ArrearsPeriodEnd
            };
            db.PaySlips.Add(draft);
            await db.SaveChangesAsync();

            return draft;
        });

        foreach (var expected in new[] { 600m, 400m })
        {
            var token = ConcurrencyTokenHelper.ToHeader(slip.xmin);
            var client = CreateIdempotentClient(token);
            var (rsp, _) = await client.POSTAsync<RegeneratePayslipEndpoint, RegeneratePayslipRequest, EmptyResponse>(
                               new() { Id = slip.Id, IfMatch = token });
            rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
            await AssertOvertimeAsync(slip.Id, expected);
            slip = await ExecuteDbContextAsync(async db =>
            {
                var sheet = await db.TimeSheets.SingleAsync(t
                                => t.EmployeeId == DefaultEmployeeId && t.Date == ArrearsPeriodStart.AddDays(2));
                sheet.HoursObserved = 0;
                await db.SaveChangesAsync();

                return await db.PaySlips.AsNoTracking().SingleAsync(p => p.Id == slip.Id);
            });
        }
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task RegeneratePayslip_RetroactiveRevision_UsesRunPayDateMonth(bool scheduledMonth)
    {
        var salaryId = await SeedRetroactiveRevisionAsync();
        var slip = await ExecuteDbContextAsync(async db =>
        {
            var draft = new PaySlip
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, SalaryId = salaryId,
                PayrollRun = new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId,
                    PayPeriodStart = ArrearsPeriodStart, PayPeriodEnd = ArrearsPeriodEnd,
                    PayDate = scheduledMonth ? ArrearsPeriodEnd : ArrearsPeriodEnd.AddDays(1)
                },
                Status = PayslipStatus.Draft, PayPeriodStart = ArrearsPeriodStart, PayPeriodEnd = ArrearsPeriodEnd
            };
            db.PaySlips.Add(draft);
            await db.SaveChangesAsync();

            return draft;
        });
        var token = ConcurrencyTokenHelper.ToHeader(slip.xmin);
        var client = CreateIdempotentClient(token);
        var (rsp, _) = await client.POSTAsync<RegeneratePayslipEndpoint, RegeneratePayslipRequest, EmptyResponse>(
                           new() { Id = slip.Id, IfMatch = token });

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        if (scheduledMonth)
            await AssertRetroactiveArrearsAsync(slip.Id);
        else
        {
            var arrears = await ExecuteDbContextAsync(db =>
                              db.PaySlipLineItems.AnyAsync(l => l.PaySlipId == slip.Id && l.IsArrears));
            arrears.ShouldBeFalse();
        }
    }

    [Fact]
    public async Task RegeneratePayslip_DraftStatus_Succeeds()
    {
        var payslipId = Guid.Empty;
        var token = string.Empty;
        var isolatedOrganizationId = DefaultOrganizationId;
        var customEmpId = Guid.NewGuid();
        var isolatedUserId = Guid.NewGuid();
        var periodStart = new DateOnly(2025, 8, 1);
        var periodEnd = new DateOnly(2025, 8, 31);

        await ExecuteDbContextAsync(
            async db =>
            {
                var user = new User
                {
                    Id = isolatedUserId, Email = $"regen_{Guid.NewGuid():N}@test.com",
                    ClerkId = Guid.NewGuid().ToString(), OrganizationId = isolatedOrganizationId
                };
                db.Users.Add(user);

                var paySchedule = new PaySchedule
                {
                    OrganizationId = isolatedOrganizationId,
                    PayScheduleType = PayScheduleType.Monthly,
                    WorkingDaysCalculationType = WorkingDaysCalculationType.ActualDaysInAMonth
                };
                db.PaySchedules.Add(paySchedule);

                var branch = new Branch { OrganizationId = isolatedOrganizationId, Name = "Regen branch", Code = "RG" };
                db.Branches.Add(branch);
                db.Employees.Add(
                    new()
                    {
                        Id = customEmpId,
                        OrganizationId = isolatedOrganizationId,
                        UserId = user.Id,
                        Status = EmployeeStatus.Active,
                        JoinedAt = periodStart.AddDays(-10),
                        Assignments =
                        [
                            new()
                            {
                                OrganizationId = isolatedOrganizationId, EffectiveFrom = periodStart.AddDays(-10),
                                BranchId = branch.Id
                            }
                        ]
                    });

                var basicComp = new EarningComponent
                {
                    OrganizationId = isolatedOrganizationId, DisplayName = "Basic", EarningType = EarningType.Basic,
                    Status = ComponentStatus.Active, ValueType = ComponentValueType.FlatAmount
                };
                db.EarningComponents.Add(basicComp);

                var salary = new Salary
                {
                    OrganizationId = isolatedOrganizationId, EmployeeId = customEmpId,
                    EffectiveFrom = periodStart.AddDays(-10),
                    AnnualCtc = 120000m
                };
                db.Salaries.Add(salary);
                await db.SaveChangesAsync();

                db.SalaryEarnings.Add(
                    new()
                    {
                        OrganizationId = isolatedOrganizationId, SalaryId = salary.Id,
                        EarningComponentId = basicComp.Id,
                        CalculationType = ComponentValueType.FlatAmount, Value = 10000m // Expected Basic
                    });

                var payslip = new PaySlip
                {
                    OrganizationId = isolatedOrganizationId, EmployeeId = customEmpId, SalaryId = salary.Id,
                    Status = PayslipStatus.Draft, PayPeriodStart = periodStart, PayPeriodEnd = periodEnd,
                    GrossPay = 1m, NetPay = 1m
                };
                db.PaySlips.Add(payslip);
                await db.SaveChangesAsync();

                db.PaySlipLineItems.Add(
                    new()
                    {
                        OrganizationId = isolatedOrganizationId, PaySlipId = payslip.Id, ComponentName = "Old Basic",
                        ComponentType = PayslipLineItemType.Earning, Amount = 1m
                    });
                await db.SaveChangesAsync();

                payslipId = payslip.Id;
                token = ConcurrencyTokenHelper.ToHeader(payslip.xmin);
            },
            isolatedOrganizationId);

        var req = new RegeneratePayslipRequest
        {
            Id = payslipId,
            IfMatch = token,
            FnfEmployeeDetails = new()
            {
                EmployeeId = customEmpId,
                RequiredNoticeDays = 30,
                NoticeDaysServed = 15,
                ActiveLeaveBalance = 10m
            }
        };
        var client = CreateIdempotentClient(token);

        client.DefaultRequestHeaders.Remove("X-Test-EmployeeId");
        client.DefaultRequestHeaders.Add("X-Test-EmployeeId", customEmpId.ToString());
        client.DefaultRequestHeaders.Remove("X-Test-UserId");
        client.DefaultRequestHeaders.Add("X-Test-UserId", isolatedUserId.ToString());
        client.DefaultRequestHeaders.Remove("X-Test-OrganizationId");
        client.DefaultRequestHeaders.Add("X-Test-OrganizationId", isolatedOrganizationId.ToString());

        var (rsp, _) = await client.POSTAsync<RegeneratePayslipEndpoint, RegeneratePayslipRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        // Pass isolatedOrganizationId to bypass DefaultOrganizationId organization filters during assertion
        var updatedPayslip = await ExecuteDbContextAsync(
                                 async db =>
                                     await db.PaySlips.Include(p => p.LineItems).FirstAsync(p => p.Id == payslipId),
                                 isolatedOrganizationId);

        updatedPayslip.ShouldNotBeNull();
        updatedPayslip.Status.ShouldBe(PayslipStatus.Draft);
        updatedPayslip.GrossPay.ShouldBe(10000m);
        updatedPayslip.NetPay.ShouldBe(10000m);

        updatedPayslip.LineItems.Count.ShouldBe(1);
        updatedPayslip.LineItems.First().ComponentName.ShouldBe("Basic");
        updatedPayslip.LineItems.First().Amount.ShouldBe(10000m);
    }

    [Fact]
    public async Task RegeneratePayslip_FinalizedStatus_ReturnsConflict()
    {
        var payslipId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var salary = new Salary
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, EffectiveFrom = new(2025, 1, 1),
                AnnualCtc = 60000m
            };
            db.Salaries.Add(salary);

            var payslip = new PaySlip
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, SalaryId = salary.Id,
                Status = PayslipStatus.Generated, PayPeriodStart = new(2025, 9, 1),
                PayPeriodEnd = new(2025, 9, 30)
            };
            db.PaySlips.Add(payslip);
            await db.SaveChangesAsync();

            payslipId = payslip.Id;
            token = ConcurrencyTokenHelper.ToHeader(payslip.xmin);
        });

        var req = new RegeneratePayslipRequest { Id = payslipId, IfMatch = token };
        var client = CreateIdempotentClient(token);

        var (rsp, _) = await client.POSTAsync<RegeneratePayslipEndpoint, RegeneratePayslipRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("It must be in Draft status");
    }
}