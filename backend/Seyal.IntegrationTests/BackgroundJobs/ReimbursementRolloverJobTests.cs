using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Quartz;
using Seyal.Domain.Common;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.BackgroundJobs;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.BackgroundJobs;

public class ReimbursementRolloverJobTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task ReimbursementRolloverJob_RollsOverBalancesCorrectly()
    {
        var scopeFactory = App.Services.GetRequiredService<IServiceScopeFactory>();
        var logger = NullLogger<ReimbursementRolloverJob>.Instance;

        var branchId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var monthlyComponentId = Guid.NewGuid();
        var yearEndComponentId = Guid.NewGuid();

        // 1. Setup default data
        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
            {
                Id = branchId,
                Name = "Test Branch",
                Code = "TBR",
                OrganizationId = DefaultOrganizationId,
                Timezone = "UTC"
            };
            db.Branches.Add(branch);

            // User for employee
            var user = new User
            {
                Id = Guid.NewGuid(),
                ClerkId = Guid.NewGuid().ToString(),
                Email = $"roll_{Guid.NewGuid():N}@test.com",
                FirstName = "Roll",
                LastName = "User",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            var emp = new Employee
            {
                Id = employeeId,
                OrganizationId = DefaultOrganizationId,
                UserId = user.Id,
                Status = EmployeeStatus.Active,
                JoinedAt = new(2026, 1, 1),
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = new(2026, 1, 1), BranchId = branchId
                    }
                ]
            };
            db.Employees.Add(emp);

            var comp1 = new ReimbursementComponent
            {
                Id = monthlyComponentId,
                DisplayName = "Monthly Component",
                ReimbursementType = ReimbursementType.MedicalReimbursement,
                MaxLimit = 1000,
                CarryForwardOption = CarryForwardOption.Monthly,
                OrganizationId = DefaultOrganizationId
            };
            db.ReimbursementComponents.Add(comp1);

            var comp2 = new ReimbursementComponent
            {
                Id = yearEndComponentId,
                DisplayName = "YearEnd Component",
                ReimbursementType = ReimbursementType.FuelReimbursement,
                MaxLimit = 2000,
                CarryForwardOption = CarryForwardOption.YearEnd,
                OrganizationId = DefaultOrganizationId
            };
            db.ReimbursementComponents.Add(comp2);

            // Balances for March 2026
            var marchPeriod = FiscalPeriod.FromMonth(2026, 3);
            db.ReimbursementBalances.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = employeeId,
                    ReimbursementComponentId = monthlyComponentId,
                    FiscalPeriod = marchPeriod,
                    TotalAllotted = 1000,
                    ClaimedSoFar = 200 // Available: 800
                });

            db.ReimbursementBalances.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = employeeId,
                    ReimbursementComponentId = yearEndComponentId,
                    FiscalPeriod = marchPeriod,
                    TotalAllotted = 2000,
                    ClaimedSoFar = 500 // Available: 1500
                });

            await db.SaveChangesAsync();
        });

        // --- Test Scenario A: Rollover into April 2026 (Start of Fiscal Year) ---
        // At the start of the fiscal year, YearEnd carry forward should reset (no rollover).
        // Monthly carry forward should still roll over.
        {
            var timeProviderMock = new Mock<TimeProvider>();

            // Mid-April 2026
            timeProviderMock.Setup(t => t.GetUtcNow())
                            .Returns(new DateTimeOffset(2026, 4, 15, 12, 0, 0, TimeSpan.Zero));

            var job = new ReimbursementRolloverJob(scopeFactory, logger, timeProviderMock.Object);

            var contextMock = new Mock<IJobExecutionContext>();
            var jobDataMap = new JobDataMap
            {
                ["BranchId"] = branchId.ToString()
            };
            contextMock.Setup(c => c.MergedJobDataMap).Returns(jobDataMap);
            contextMock.Setup(c => c.CancellationToken).Returns(CancellationToken.None);

            await job.Execute(contextMock.Object);

            // Assert Scenario A
            await ExecuteDbContextAsync(async db =>
            {
                var aprilPeriod = FiscalPeriod.FromMonth(2026, 4);

                // Monthly component: should roll over 800 available balance
                var monthlyBal = await db.ReimbursementBalances
                                         .FirstAsync(b => b.EmployeeId == employeeId &&
                                                          b.ReimbursementComponentId == monthlyComponentId &&
                                                          b.FiscalPeriod.StartDate == aprilPeriod.StartDate &&
                                                          b.FiscalPeriod.EndDate == aprilPeriod.EndDate);
                monthlyBal.TotalAllotted.ShouldBe(1000 + 800);

                // YearEnd component: should reset (total allotted = max limit = 2000)
                var yearEndBal = await db.ReimbursementBalances
                                         .FirstAsync(b => b.EmployeeId == employeeId &&
                                                          b.ReimbursementComponentId == yearEndComponentId &&
                                                          b.FiscalPeriod.StartDate == aprilPeriod.StartDate &&
                                                          b.FiscalPeriod.EndDate == aprilPeriod.EndDate);
                yearEndBal.TotalAllotted.ShouldBe(2000);
            });
        }

        // --- Test Scenario B: Rollover into May 2026 (Standard Month) ---
        // Setup balances for April 2026 with some usage.
        await ExecuteDbContextAsync(async db =>
        {
            var aprilPeriod = FiscalPeriod.FromMonth(2026, 4);

            var monthlyBal = await db.ReimbursementBalances
                                     .FirstAsync(b => b.EmployeeId == employeeId &&
                                                      b.ReimbursementComponentId == monthlyComponentId &&
                                                      b.FiscalPeriod.StartDate == aprilPeriod.StartDate &&
                                                      b.FiscalPeriod.EndDate == aprilPeriod.EndDate);
            monthlyBal.ClaimedSoFar = 300; // Available: 1800 - 300 = 1500

            var yearEndBal = await db.ReimbursementBalances
                                     .FirstAsync(b => b.EmployeeId == employeeId &&
                                                      b.ReimbursementComponentId == yearEndComponentId &&
                                                      b.FiscalPeriod.StartDate == aprilPeriod.StartDate &&
                                                      b.FiscalPeriod.EndDate == aprilPeriod.EndDate);
            yearEndBal.ClaimedSoFar = 400; // Available: 2000 - 400 = 1600

            await db.SaveChangesAsync();
        });

        // Run rollover job into May 2026
        {
            var timeProviderMock = new Mock<TimeProvider>();

            // Mid-May 2026
            timeProviderMock.Setup(t => t.GetUtcNow())
                            .Returns(new DateTimeOffset(2026, 5, 15, 12, 0, 0, TimeSpan.Zero));

            var job = new ReimbursementRolloverJob(scopeFactory, logger, timeProviderMock.Object);

            var contextMock = new Mock<IJobExecutionContext>();
            var jobDataMap = new JobDataMap
            {
                ["BranchId"] = branchId.ToString()
            };
            contextMock.Setup(c => c.MergedJobDataMap).Returns(jobDataMap);
            contextMock.Setup(c => c.CancellationToken).Returns(CancellationToken.None);

            await job.Execute(contextMock.Object);

            // Assert Scenario B
            await ExecuteDbContextAsync(async db =>
            {
                var mayPeriod = FiscalPeriod.FromMonth(2026, 5);

                // Monthly component: should roll over 1500 available balance
                var monthlyBal = await db.ReimbursementBalances
                                         .FirstAsync(b => b.EmployeeId == employeeId &&
                                                          b.ReimbursementComponentId == monthlyComponentId &&
                                                          b.FiscalPeriod.StartDate == mayPeriod.StartDate &&
                                                          b.FiscalPeriod.EndDate == mayPeriod.EndDate);
                monthlyBal.TotalAllotted.ShouldBe(1000 + 1500);

                // YearEnd component: should roll over 1600 available balance (as it is not April)
                var yearEndBal = await db.ReimbursementBalances
                                         .FirstAsync(b => b.EmployeeId == employeeId &&
                                                          b.ReimbursementComponentId == yearEndComponentId &&
                                                          b.FiscalPeriod.StartDate == mayPeriod.StartDate &&
                                                          b.FiscalPeriod.EndDate == mayPeriod.EndDate);
                yearEndBal.TotalAllotted.ShouldBe(2000 + 1600);
            });
        }
    }
}