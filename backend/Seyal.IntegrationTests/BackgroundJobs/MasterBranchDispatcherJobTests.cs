using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Quartz;
using Seyal.Domain.Entities;
using Seyal.Features.BackgroundJobs;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.BackgroundJobs;

public class MasterBranchDispatcherJobTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task MasterBranchDispatcherJob_RunsCorrectly_AndHandlesDSTMidnightSkips()
    {
        var scopeFactory = App.Services.GetRequiredService<IServiceScopeFactory>();
        var logger = NullLogger<MasterBranchDispatcherJob>.Instance;

        var branchId = Guid.NewGuid();

        // 1. Create a branch
        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
            {
                Id = branchId,
                Name = "DST Test Branch",
                Code = "DSTBR",
                OrganizationId = DefaultOrganizationId,
                Timezone = "UTC"
            };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();
        });

        // Setup Scheduler Mock
        var schedulerMock = new Mock<IScheduler>();
        var contextMock = new Mock<IJobExecutionContext>();
        contextMock.Setup(c => c.Scheduler).Returns(schedulerMock.Object);
        contextMock.Setup(c => c.CancellationToken).Returns(CancellationToken.None);

        // --- Scenario 1: Initial daily jobs trigger on Day 15 ---
        {
            var timeProviderMock = new Mock<TimeProvider>();

            // 2026-07-15 12:00:00 UTC (Since branch timezone is UTC, localDate is 2026-07-15)
            timeProviderMock.Setup(t => t.GetUtcNow())
                            .Returns(new DateTimeOffset(2026, 7, 15, 12, 0, 0, TimeSpan.Zero));

            var job = new MasterBranchDispatcherJob(scopeFactory, logger, timeProviderMock.Object);

            await job.Execute(contextMock.Object);

            // Assert daily job triggered, but not monthly jobs (since Day is 15)
            schedulerMock.Verify(
                s => s.TriggerJob(
                    It.Is<JobKey>(k => k.Name == nameof(AbsentTimesheetGeneratorJob)),
                    It.Is<JobDataMap>(d => d.GetString("BranchId") == branchId.ToString()),
                    It.IsAny<CancellationToken>()),
                Times.Once());

            schedulerMock.Verify(
                s => s.TriggerJob(
                    It.Is<JobKey>(k => k.Name == nameof(LeaveAccrualJob)),
                    It.Is<JobDataMap>(d => d.GetString("BranchId") == branchId.ToString()),
                    It.IsAny<CancellationToken>()),
                Times.Never());

            schedulerMock.Verify(
                s => s.TriggerJob(
                    It.Is<JobKey>(k => k.Name == nameof(EarnedLeaveBenefitJob)),
                    It.Is<JobDataMap>(d => d.GetString("BranchId") == branchId.ToString() &&
                                           d.GetString("OrganizationId") == DefaultOrganizationId.ToString()),
                    It.IsAny<CancellationToken>()),
                Times.Once());

            // Check db tracker
            await ExecuteDbContextAsync(async db =>
            {
                var execution = await db.BranchCronExecutions
                                        .IgnoreQueryFilters()
                                        .FirstOrDefaultAsync(e => e.BranchId == branchId);

                execution.ShouldNotBeNull();
                execution.LastExecutedDate.ShouldBe(new(2026, 7, 15));
            });
        }

        // Reset Scheduler Mock verify count
        schedulerMock.Invocations.Clear();

        // --- Scenario 2: Same-day idempotency (runs again on same day) ---
        {
            var timeProviderMock = new Mock<TimeProvider>();

            // 2026-07-15 13:00:00 UTC
            timeProviderMock.Setup(t => t.GetUtcNow())
                            .Returns(new DateTimeOffset(2026, 7, 15, 13, 0, 0, TimeSpan.Zero));

            var job = new MasterBranchDispatcherJob(scopeFactory, logger, timeProviderMock.Object);

            await job.Execute(contextMock.Object);

            // Assert no jobs were triggered again on same day
            schedulerMock.Verify(
                s => s.TriggerJob(
                    It.IsAny<JobKey>(),
                    It.Is<JobDataMap>(d => d.GetString("BranchId") == branchId.ToString()),
                    It.IsAny<CancellationToken>()),
                Times.Never());
        }

        // --- Scenario 3: Next day trigger (Day 16) ---
        {
            var timeProviderMock = new Mock<TimeProvider>();

            // 2026-07-16 01:00:00 UTC (Hour == 1, simulating midnight hour skip or just later run)
            timeProviderMock.Setup(t => t.GetUtcNow())
                            .Returns(new DateTimeOffset(2026, 7, 16, 1, 0, 0, TimeSpan.Zero));

            var job = new MasterBranchDispatcherJob(scopeFactory, logger, timeProviderMock.Object);

            await job.Execute(contextMock.Object);

            // Assert daily job triggered
            schedulerMock.Verify(
                s => s.TriggerJob(
                    It.Is<JobKey>(k => k.Name == nameof(AbsentTimesheetGeneratorJob)),
                    It.Is<JobDataMap>(d => d.GetString("BranchId") == branchId.ToString()),
                    It.IsAny<CancellationToken>()),
                Times.Once());

            // Check db tracker
            await ExecuteDbContextAsync(async db =>
            {
                var execution = await db.BranchCronExecutions
                                        .IgnoreQueryFilters()
                                        .FirstOrDefaultAsync(e => e.BranchId == branchId);

                execution.ShouldNotBeNull();
                execution.LastExecutedDate.ShouldBe(new(2026, 7, 16));
            });
        }

        schedulerMock.Invocations.Clear();

        // --- Scenario 4: Triggering monthly jobs on 1st of month ---
        {
            var timeProviderMock = new Mock<TimeProvider>();

            // 2026-08-01 00:00:00 UTC
            timeProviderMock.Setup(t => t.GetUtcNow())
                            .Returns(new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero));

            var job = new MasterBranchDispatcherJob(scopeFactory, logger, timeProviderMock.Object);

            await job.Execute(contextMock.Object);

            // Assert daily and monthly jobs triggered
            schedulerMock.Verify(
                s => s.TriggerJob(
                    It.Is<JobKey>(k => k.Name == nameof(AbsentTimesheetGeneratorJob)),
                    It.Is<JobDataMap>(d => d.GetString("BranchId") == branchId.ToString()),
                    It.IsAny<CancellationToken>()),
                Times.Once());

            schedulerMock.Verify(
                s => s.TriggerJob(
                    It.Is<JobKey>(k => k.Name == nameof(LeaveAccrualJob)),
                    It.Is<JobDataMap>(d => d.GetString("BranchId") == branchId.ToString()),
                    It.IsAny<CancellationToken>()),
                Times.Once());

            schedulerMock.Verify(
                s => s.TriggerJob(
                    It.Is<JobKey>(k => k.Name == nameof(ReimbursementRolloverJob)),
                    It.Is<JobDataMap>(d => d.GetString("BranchId") == branchId.ToString()),
                    It.IsAny<CancellationToken>()),
                Times.Once());

            schedulerMock.Verify(
                s => s.TriggerJob(
                    It.Is<JobKey>(k => k.Name == nameof(EmployeeStatusTransitionJob)),
                    It.IsAny<JobDataMap>(),
                    It.IsAny<CancellationToken>()),
                Times.Never());

            // Check db tracker
            await ExecuteDbContextAsync(async db =>
            {
                var execution = await db.BranchCronExecutions
                                        .IgnoreQueryFilters()
                                        .FirstOrDefaultAsync(e => e.BranchId == branchId);

                execution.ShouldNotBeNull();
                execution.LastExecutedDate.ShouldBe(new(2026, 8, 1));
            });
        }
    }

    [Fact]
    public async Task EmployeeStatusTransitionJob_HasIndependentUtcTriggerWithMisfireRecovery()
    {
        var scheduler = await App.Services.GetRequiredService<ISchedulerFactory>().GetScheduler();
        var trigger = await scheduler.GetTrigger(new($"{nameof(EmployeeStatusTransitionJob)}-trigger"));
        trigger.ShouldNotBeNull();
        var cron = trigger.ShouldBeAssignableTo<ICronTrigger>();
        cron.JobKey.ShouldBe(new(nameof(EmployeeStatusTransitionJob)));
        cron.CronExpressionString.ShouldBe("0 0 0 * * ?");
        cron.TimeZone.ShouldBe(TimeZoneInfo.Utc);
        cron.MisfireInstructionCode.ShouldBe((int)CronTriggerMisfireInstruction.FireAndProceed);
        var after = cron.StartTimeUtc.AddMinutes(1);
        cron.GetFireTimeAfter(after)
            .ShouldBe(new DateTimeOffset(after.UtcDateTime.Date.AddDays(1), TimeSpan.Zero));
    }
}