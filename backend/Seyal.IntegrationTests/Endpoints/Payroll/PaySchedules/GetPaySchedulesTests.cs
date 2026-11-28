using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.PaySchedules;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.PaySchedules;

public class GetPaySchedulesTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(20), InlineData(null)]
    public async Task GetPaySchedules_FilteringViaGridify_Succeeds(int? cutoffDay)
    {
        await ExecuteDbContextAsync(async db =>
        {
            var schedule1 = new PaySchedule
            {
                OrganizationId = DefaultOrganizationId,
                PayScheduleType = PayScheduleType.Monthly,
                PayDay = PayDayType.EndOfTheMonth,
                WorkingDaysCalculationType = WorkingDaysCalculationType.ActualDaysInAMonth
            };
            var schedule2 = new PaySchedule
            {
                OrganizationId = DefaultOrganizationId,
                PayScheduleType = PayScheduleType.Monthly,
                PayDay = PayDayType.CustomDay,
                CustomPayDay = 10,
                WorkingDaysCalculationType = WorkingDaysCalculationType.FixedWorkingDaysPerMonth,
                MidMonthJoinBehavior = MidMonthJoinBehavior.DeferToNextCycle,
                DeferralCutoffDay = cutoffDay
            };

            await db.PaySchedules.AddRangeAsync(schedule1, schedule2);
            await db.SaveChangesAsync();
        });

        var req = new GetPaySchedulesRequest { Filter = "payDay=CustomDay" };

        var client = CreateClient();
        var (rsp, res) =
            await client.GETAsync<GetPaySchedulesEndpoint, GetPaySchedulesRequest, Paging<PayScheduleResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);
        res.Data.First().PayDay.ShouldBe(PayDayType.CustomDay);
        res.Data.First().CustomPayDay.ShouldBe(10);
        res.Data.First().MidMonthJoinBehavior.ShouldBe(MidMonthJoinBehavior.DeferToNextCycle);
        res.Data.First().DeferralCutoffDay.ShouldBe(cutoffDay);
    }

    [Fact]
    public async Task GetPaySchedules_IncludeDeleted_Succeeds()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var schedule = new PaySchedule
            {
                OrganizationId = DefaultOrganizationId,
                PayScheduleType = PayScheduleType.Monthly,
                PayDay = PayDayType.EndOfTheMonth,
                WorkingDaysCalculationType = WorkingDaysCalculationType.ActualDaysInAMonth,
                DeletedAt = DateTime.UtcNow // Soft deleted
            };

            db.PaySchedules.Add(schedule);
            await db.SaveChangesAsync();
        });

        var reqNormal = new GetPaySchedulesRequest { IncludeDeleted = false };
        var reqDeleted = new GetPaySchedulesRequest { IncludeDeleted = true };

        var client = CreateClient();

        var (rspNormal, resNormal) =
            await client.GETAsync<GetPaySchedulesEndpoint, GetPaySchedulesRequest, Paging<PayScheduleResponse>>(
                reqNormal);
        rspNormal.StatusCode.ShouldBe(HttpStatusCode.OK);
        resNormal.Data.ShouldBeEmpty();

        var (rspDeleted, resDeleted) =
            await client.GETAsync<GetPaySchedulesEndpoint, GetPaySchedulesRequest, Paging<PayScheduleResponse>>(
                reqDeleted);
        rspDeleted.StatusCode.ShouldBe(HttpStatusCode.OK);
        resDeleted.Data.Count().ShouldBe(1);
    }
}