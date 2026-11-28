using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Features.Attendance.Sessions;
using Seyal.Features.Common;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Sessions;

public class BatchCreateSessionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task BatchCreateSession_MultipleForSameEmployee_AggregatesTimesheet()
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(11));

        var req = new BatchCreateSessionRequest
        {
            Sessions =
            [
                new()
                {
                    EmployeeId = DefaultEmployeeId, Date = date,
                    CheckIn = date.ToDateTime(new(9, 0), DateTimeKind.Utc),
                    CheckOut = date.ToDateTime(new(12, 0), DateTimeKind.Utc) // 3 hours
                },
                new()
                {
                    EmployeeId = DefaultEmployeeId, Date = date,
                    CheckIn = date.ToDateTime(new(13, 0), DateTimeKind.Utc),
                    CheckOut = date.ToDateTime(new(17, 0), DateTimeKind.Utc) // 4 hours
                }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.POSTAsync<BatchCreateSessionEndpoint, BatchCreateSessionRequest, BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Successful.Count.ShouldBe(2);

        // Timesheet Ripple Verification (3 + 4 = 7 hours)
        var timesheet = await ExecuteDbContextAsync(async db =>
                            await db.TimeSheets.FirstOrDefaultAsync(t
                                => t.EmployeeId == DefaultEmployeeId && t.Date == date));
        timesheet.ShouldNotBeNull();
        timesheet.HoursWorked.ShouldBe(7m);
    }

    [Fact]
    public async Task BatchCreateSession_MixedSuccess_ReturnsPartialSuccess()
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(12));

        var req = new BatchCreateSessionRequest
        {
            Sessions =
            [
                new()
                {
                    EmployeeId = DefaultEmployeeId, Date = date,
                    CheckIn = date.ToDateTime(new(9, 0), DateTimeKind.Utc),
                    CheckOut = date.ToDateTime(new(12, 0), DateTimeKind.Utc)
                }, // Index 0: OK
                new()
                {
                    EmployeeId = Guid.NewGuid(), Date = date,
                    CheckIn = DateTime.UtcNow
                }, // Index 1: Fails (Employee Not Found)
                new()
                {
                    EmployeeId = DefaultEmployeeId, Date = date,
                    CheckIn = date.ToDateTime(new(13, 0), DateTimeKind.Utc),
                    CheckOut = date.ToDateTime(new(9, 0), DateTimeKind.Utc)
                } // Index 2: Fails (Validation)
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.POSTAsync<BatchCreateSessionEndpoint, BatchCreateSessionRequest, BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(2);

        res.Successful.Any(s => s.Index == 0).ShouldBeTrue();
        res.Failed.First(f => f.Index == 1).Status.ShouldBe(404);
        res.Failed.First(f => f.Index == 2).Status.ShouldBe(400);
    }

    [Fact]
    public async Task BatchCreateSession_OverlappingMiddleItem_RollsBackOnlyThatItemAndItsRollup()
    {
        var date = new DateOnly(2026, 11, 9);
        var req = new BatchCreateSessionRequest
        {
            Sessions =
            [
                new()
                {
                    EmployeeId = DefaultEmployeeId, Date = date,
                    CheckIn = date.ToDateTime(new(8, 0), DateTimeKind.Utc),
                    CheckOut = date.ToDateTime(new(10, 0), DateTimeKind.Utc)
                },
                new()
                {
                    EmployeeId = DefaultEmployeeId, Date = date,
                    CheckIn = date.ToDateTime(new(9, 0), DateTimeKind.Utc),
                    CheckOut = date.ToDateTime(new(11, 0), DateTimeKind.Utc)
                },
                new()
                {
                    EmployeeId = DefaultEmployeeId, Date = date,
                    CheckIn = date.ToDateTime(new(12, 0), DateTimeKind.Utc),
                    CheckOut = date.ToDateTime(new(13, 0), DateTimeKind.Utc)
                }
            ]
        };
        var (rsp, response) = await CreateIdempotentClient()
                                  .POSTAsync<BatchCreateSessionEndpoint, BatchCreateSessionRequest,
                                      BatchOperationResponse>(req);
        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        response.Successful.Select(s => s.Index).ShouldBe([0, 2]);
        response.Failed.Count.ShouldBe(1);
        response.Failed[0].Index.ShouldBe(1);
        response.Failed[0].Status.ShouldBe(409);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.AttendanceSessions.AsNoTracking().CountAsync(s => s.Date == date)).ShouldBe(2);
            var sheet = await db.TimeSheets.AsNoTracking().SingleAsync(t => t.Date == date);
            sheet.HoursWorked.ShouldBe(3m);
        });
    }
}