using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.PaySchedules;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.PaySchedules;

public class CreatePayScheduleTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(MidMonthJoinBehavior.ProcessInCurrentCycle, null),
     InlineData(MidMonthJoinBehavior.DeferToNextCycle, 20), InlineData(MidMonthJoinBehavior.DeferToNextCycle, null)]
    public async Task CreatePaySchedule_Standard_Succeeds(MidMonthJoinBehavior behavior, int? cutoffDay)
    {
        var req = new CreatePayScheduleRequest
        {
            PayScheduleType = PayScheduleType.Monthly,
            PayDay = PayDayType.EndOfTheMonth,
            WorkingDaysCalculationType = WorkingDaysCalculationType.ActualDaysInAMonth,
            IncludeHolidays = true,
            IncludeWeekends = false,
            MidMonthJoinBehavior = behavior,
            DeferralCutoffDay = cutoffDay
        };

        var client = CreateIdempotentClient();
        var (rsp, res) =
            await client.POSTAsync<CreatePayScheduleEndpoint, CreatePayScheduleRequest, PayScheduleResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.PayDay.ShouldBe(PayDayType.EndOfTheMonth);
        res.CustomPayDay.ShouldBeNull();
        res.FixedWorkingDays.ShouldBeNull();
        res.MidMonthJoinBehavior.ShouldBe(behavior);
        res.DeferralCutoffDay.ShouldBe(cutoffDay);

        var schedule = await FindEntityAsync<PaySchedule>(res.Id);
        schedule.ShouldNotBeNull();
        schedule.CustomPayDay.ShouldBeNull();
        schedule.MidMonthJoinBehavior.ShouldBe(behavior);
        schedule.DeferralCutoffDay.ShouldBe(cutoffDay);
    }

    [Fact]
    public async Task CreatePaySchedule_CustomDay_Succeeds()
    {
        var req = new CreatePayScheduleRequest
        {
            PayScheduleType = PayScheduleType.Monthly,
            PayDay = PayDayType.CustomDay,
            CustomPayDay = 25,
            WorkingDaysCalculationType = WorkingDaysCalculationType.FixedWorkingDaysPerMonth,
            FixedWorkingDays = 22,
            IncludeHolidays = false,
            IncludeWeekends = true
        };

        var client = CreateIdempotentClient();
        var (rsp, res) =
            await client.POSTAsync<CreatePayScheduleEndpoint, CreatePayScheduleRequest, PayScheduleResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.PayDay.ShouldBe(PayDayType.CustomDay);
        res.CustomPayDay.ShouldBe(25);
        res.FixedWorkingDays.ShouldBe(22);

        var schedule = await FindEntityAsync<PaySchedule>(res.Id);
        schedule.ShouldNotBeNull();
        schedule.CustomPayDay.ShouldBe(25);
        schedule.FixedWorkingDays.ShouldBe(22);
    }

    [Fact]
    public async Task CreatePaySchedule_MissingConditionalFields_ReturnsBadRequest()
    {
        var req = new CreatePayScheduleRequest
        {
            PayScheduleType = PayScheduleType.Monthly,
            PayDay = PayDayType.CustomDay,

            // Missing CustomPayDay
            WorkingDaysCalculationType = WorkingDaysCalculationType.FixedWorkingDaysPerMonth

            // Missing FixedWorkingDays
        };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.POSTAsync<CreatePayScheduleEndpoint, CreatePayScheduleRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("CustomPayDay is required");
        content.ShouldContain("FixedWorkingDays is required");
    }
}