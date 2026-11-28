using System.Net;
using System.Text.Json;
using FastEndpoints;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.PaySchedules;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.PaySchedules;

public class UpdatePayScheduleTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(MidMonthJoinBehavior.DeferToNextCycle, 20),
     InlineData(MidMonthJoinBehavior.DeferToNextCycle, null),
     InlineData(MidMonthJoinBehavior.ProcessInCurrentCycle, null)]
    public async Task UpdatePaySchedule_Valid_Succeeds(MidMonthJoinBehavior behavior, int? cutoffDay)
    {
        var scheduleId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var schedule = new PaySchedule
            {
                OrganizationId = DefaultOrganizationId,
                PayScheduleType = PayScheduleType.Monthly,
                PayDay = PayDayType.EndOfTheMonth,
                WorkingDaysCalculationType = WorkingDaysCalculationType.ActualDaysInAMonth,
                MidMonthJoinBehavior = behavior == MidMonthJoinBehavior.DeferToNextCycle
                                           ? MidMonthJoinBehavior.ProcessInCurrentCycle
                                           : MidMonthJoinBehavior.DeferToNextCycle,
                DeferralCutoffDay = 15
            };
            db.PaySchedules.Add(schedule);
            await db.SaveChangesAsync();

            scheduleId = schedule.Id;
            token = ConcurrencyTokenHelper.ToHeader(schedule.xmin);
        });

        var req = new UpdatePayScheduleRequest
        {
            Id = scheduleId,
            IfMatch = token,
            PayScheduleType = PayScheduleType.Monthly,
            PayDay = PayDayType.CustomDay,
            CustomPayDay = 15,
            WorkingDaysCalculationType = WorkingDaysCalculationType.ActualDaysInAMonth,
            MidMonthJoinBehavior = behavior,
            DeferralCutoffDay = cutoffDay
        };

        var client = CreateIdempotentClient(token);
        var (rsp, res) =
            await client.PATCHAsync<UpdatePayScheduleEndpoint, UpdatePayScheduleRequest, PayScheduleResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.MidMonthJoinBehavior.ShouldBe(behavior);
        res.DeferralCutoffDay.ShouldBe(cutoffDay);

        var updated = await FindEntityAsync<PaySchedule>(scheduleId);
        updated.ShouldNotBeNull();
        updated.PayDay.ShouldBe(PayDayType.CustomDay);
        updated.CustomPayDay.ShouldBe(15);
        updated.MidMonthJoinBehavior.ShouldBe(behavior);
        updated.DeferralCutoffDay.ShouldBe(cutoffDay);
    }

    [Fact]
    public async Task UpdatePaySchedule_InvalidConditional_ReturnsBadRequest()
    {
        var scheduleId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var schedule = new PaySchedule
            {
                OrganizationId = DefaultOrganizationId,
                PayScheduleType = PayScheduleType.Monthly,
                PayDay = PayDayType.EndOfTheMonth,
                WorkingDaysCalculationType = WorkingDaysCalculationType.ActualDaysInAMonth
            };
            db.PaySchedules.Add(schedule);
            await db.SaveChangesAsync();

            scheduleId = schedule.Id;
            token = ConcurrencyTokenHelper.ToHeader(schedule.xmin);
        });

        var req = new UpdatePayScheduleRequest
        {
            Id = scheduleId,
            IfMatch = token,
            PayScheduleType = PayScheduleType.Monthly,
            PayDay = PayDayType.CustomDay,
            CustomPayDay = 35, // Invalid, out of bounds (1-31)
            WorkingDaysCalculationType = WorkingDaysCalculationType.ActualDaysInAMonth
        };

        var client = CreateIdempotentClient(token);
        var (rsp, _) = await client.PATCHAsync<UpdatePayScheduleEndpoint, UpdatePayScheduleRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("CustomPayDay must be between 1 and 31");
    }

    [Fact]
    public async Task UpdatePaySchedule_MismatchedToken_ReturnsPreconditionFailed()
    {
        var scheduleId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var schedule = new PaySchedule
            {
                OrganizationId = DefaultOrganizationId,
                PayScheduleType = PayScheduleType.Monthly,
                PayDay = PayDayType.EndOfTheMonth,
                WorkingDaysCalculationType = WorkingDaysCalculationType.ActualDaysInAMonth
            };
            db.PaySchedules.Add(schedule);
            await db.SaveChangesAsync();

            scheduleId = schedule.Id;
        });

        var fakeToken = "\"999999\""; // Valid format, incorrect version

        var req = new UpdatePayScheduleRequest
        {
            Id = scheduleId,
            IfMatch = fakeToken,
            PayScheduleType = PayScheduleType.Monthly,
            PayDay = PayDayType.EndOfTheMonth,
            WorkingDaysCalculationType = WorkingDaysCalculationType.ActualDaysInAMonth
        };

        var client = CreateIdempotentClient(fakeToken);
        var (rsp, _) = await client.PATCHAsync<UpdatePayScheduleEndpoint, UpdatePayScheduleRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task UpdatePaySchedule_NotFound_Returns404()
    {
        var req = new UpdatePayScheduleRequest
        {
            Id = Guid.NewGuid(),
            IfMatch = "\"1\"",
            PayScheduleType = PayScheduleType.Monthly,
            PayDay = PayDayType.EndOfTheMonth,
            WorkingDaysCalculationType = WorkingDaysCalculationType.ActualDaysInAMonth
        };

        var client = CreateIdempotentClient("\"1\"");
        var (rsp, _) = await client.PATCHAsync<UpdatePayScheduleEndpoint, UpdatePayScheduleRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task UpdatePaySchedule_BranchOnlyPermission_IsRejectedBeforeMutation()
    {
        var id = Guid.NewGuid();
        var request = new UpdatePayScheduleRequest
        {
            Id = id, IfMatch = "\"1\"", PayScheduleType = PayScheduleType.Monthly,
            PayDay = PayDayType.EndOfTheMonth,
            WorkingDaysCalculationType = WorkingDaysCalculationType.ActualDaysInAMonth
        };
        var client = CreateIdempotentClient();
        client.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.PayrollManage);
        client.DefaultRequestHeaders.Add(
            "X-Test-PermissionScopes",
            JsonSerializer.Serialize(
                new[]
                {
                    new PermissionScopeClaim(AppPermissions.PayrollManage, false, [DefaultBranchId])
                }));
        var (response, _) =
            await client.PATCHAsync<UpdatePayScheduleEndpoint, UpdatePayScheduleRequest, EmptyResponse>(request);
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}