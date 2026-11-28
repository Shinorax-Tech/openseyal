using Microsoft.Extensions.DependencyInjection;
using Quartz;
using Seyal.Features.BackgroundJobs;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.BackgroundJobs;

public class LocationTelemetryQuartzScheduleTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task QuartzConfiguration_RegistersLocationTelemetryJobsWithExpectedSchedules()
    {
        var scheduler = await App.Services.GetRequiredService<ISchedulerFactory>().GetScheduler();

        var routeSyncTriggers = await scheduler.GetTriggersOfJob(new(nameof(HourlyRouteSyncJob)));
        var staleMonitorTriggers = await scheduler.GetTriggersOfJob(new(nameof(StaleSessionMonitorJob)));

        routeSyncTriggers.ShouldHaveSingleItem();
        staleMonitorTriggers.ShouldHaveSingleItem();
        ((ICronTrigger)routeSyncTriggers.Single()).CronExpressionString.ShouldBe("0 0 * * * ?");
        ((ICronTrigger)staleMonitorTriggers.Single()).CronExpressionString.ShouldBe("0 0/5 * * * ?");
    }
}