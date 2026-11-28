using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.PaySchedules;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.PaySchedules;

public class DeletePayScheduleTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeletePaySchedule_Valid_DeletesSuccessfully()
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

        var req = new DeletePayScheduleRequest { Id = scheduleId, IfMatch = token };
        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client.DELETEAsync<DeletePayScheduleEndpoint, DeletePayScheduleRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var deleted = await FindEntityAsync<PaySchedule>(scheduleId);
        deleted.ShouldBeNull(); // Soft deleted or physically removed
    }

    [Fact]
    public async Task RestorePaySchedule_DeletedSchedule_RequiresCurrentVersion()
    {
        var schedule = await ExecuteDbContextAsync(async db =>
        {
            var deleted = new PaySchedule
            {
                OrganizationId = DefaultOrganizationId,
                PayScheduleType = PayScheduleType.Monthly,
                PayDay = PayDayType.EndOfTheMonth,
                WorkingDaysCalculationType = WorkingDaysCalculationType.ActualDaysInAMonth,
                DeletedAt = DateTime.UtcNow
            };
            db.PaySchedules.Add(deleted);
            await db.SaveChangesAsync();

            return deleted;
        });

        var request = new RestorePayScheduleRequest { Id = schedule.Id };
        var (stale, _) = await CreateIdempotentClient((schedule.xmin + 1).ToString())
                             .POSTAsync<RestorePayScheduleEndpoint, RestorePayScheduleRequest, EmptyResponse>(request);
        stale.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);

        var (restored, response) = await CreateIdempotentClient(schedule)
                                       .POSTAsync<RestorePayScheduleEndpoint, RestorePayScheduleRequest,
                                           PayScheduleResponse>(request);
        restored.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Id.ShouldBe(schedule.Id);
        response.DeletedAt.ShouldBeNull();

        var active = await ExecuteDbContextAsync(db => db.PaySchedules.AnyAsync(p => p.Id == schedule.Id));
        active.ShouldBeTrue();
    }

    [Fact]
    public async Task DeletePaySchedule_NotFound_Returns404()
    {
        var req = new DeletePayScheduleRequest { Id = Guid.NewGuid(), IfMatch = "\"1\"" };
        var client = CreateIdempotentClient("1");

        var (rsp, _) =
            await client.DELETEAsync<DeletePayScheduleEndpoint, DeletePayScheduleRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}