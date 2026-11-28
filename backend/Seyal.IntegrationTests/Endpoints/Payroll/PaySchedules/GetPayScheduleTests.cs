using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.PaySchedules;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.PaySchedules;

public class GetPayScheduleTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(20), InlineData(null)]
    public async Task GetPaySchedule_ValidId_ReturnsExpectedData(int? cutoffDay)
    {
        var scheduleId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var schedule = new PaySchedule
            {
                OrganizationId = DefaultOrganizationId,
                PayScheduleType = PayScheduleType.Monthly,
                PayDay = PayDayType.CustomDay,
                CustomPayDay = 15,
                WorkingDaysCalculationType = WorkingDaysCalculationType.FixedWorkingDaysPerMonth,
                FixedWorkingDays = 20,
                IncludeHolidays = true,
                IncludeWeekends = false,
                MidMonthJoinBehavior = MidMonthJoinBehavior.DeferToNextCycle,
                DeferralCutoffDay = cutoffDay
            };
            db.PaySchedules.Add(schedule);
            await db.SaveChangesAsync();

            scheduleId = schedule.Id;
        });

        var client = CreateClient();
        var req = new GetPayScheduleRequest { Id = scheduleId };

        var (rsp, res) = await client.GETAsync<GetPayScheduleEndpoint, GetPayScheduleRequest, PayScheduleResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(scheduleId);
        res.PayScheduleType.ShouldBe(PayScheduleType.Monthly);
        res.PayDay.ShouldBe(PayDayType.CustomDay);
        res.CustomPayDay.ShouldBe(15);
        res.WorkingDaysCalculationType.ShouldBe(WorkingDaysCalculationType.FixedWorkingDaysPerMonth);
        res.FixedWorkingDays.ShouldBe(20);
        res.IncludeHolidays.ShouldBeTrue();
        res.IncludeWeekends.ShouldBeFalse();
        res.MidMonthJoinBehavior.ShouldBe(MidMonthJoinBehavior.DeferToNextCycle);
        res.DeferralCutoffDay.ShouldBe(cutoffDay);
        res.ConcurrencyToken.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task GetPaySchedule_InvalidId_ReturnsNotFound()
    {
        var client = CreateClient();
        var req = new GetPayScheduleRequest { Id = Guid.NewGuid() };

        var (rsp, _) = await client.GETAsync<GetPayScheduleEndpoint, GetPayScheduleRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}