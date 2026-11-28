using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Quartz;
using Seyal.Domain.Enums;
using Seyal.Features.BackgroundJobs;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Wfh;

public class WfhDailyGenerationTests(SeyalAppFixture app) : WfhTestBase(app)
{
    [Fact]
    public async Task ApprovedWfhWithoutPunchCreatesAbsentSheet()
    {
        await SeedRequestAsync(RequestStatus.Approved);
        var clock = new Mock<TimeProvider>();
        clock.Setup(t => t.GetUtcNow()).Returns(new DateTimeOffset(2026, 10, 9, 2, 0, 0, TimeSpan.Zero));
        var context = new Mock<IJobExecutionContext>();
        context.Setup(x => x.MergedJobDataMap).Returns(new JobDataMap { ["BranchId"] = DefaultBranchId.ToString() });
        var job = new AbsentTimesheetGeneratorJob(
            App.Services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<AbsentTimesheetGeneratorJob>.Instance,
            clock.Object);
        await job.Execute(context.Object);
        var sheet = await ExecuteDbContextAsync(db => db.TimeSheets.AsNoTracking()
                                                        .SingleAsync(t
                                                            => t.EmployeeId == DefaultEmployeeId && t.Date == Today));
        sheet.Status.ShouldBe(AttendanceStatus.Absent);
    }
}