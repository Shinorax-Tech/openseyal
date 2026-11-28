using System.Net;
using System.Text;
using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Sessions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Sessions;

public class CreateSessionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task CreateSession_ValidData_CreatesSession_RecalculatesTimesheet_AndAudits()
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10));

        var checkIn = date.ToDateTime(new(9, 0), DateTimeKind.Unspecified);
        var checkOut = date.ToDateTime(new(13, 0), DateTimeKind.Unspecified); // 4 hours

        var req = new CreateSessionRequest
        {
            EmployeeId = DefaultEmployeeId,
            Date = date,
            CheckInTime = TimeOnly.FromDateTime(checkIn),
            CheckOutTime = TimeOnly.FromDateTime(checkOut),
            Reason = "Correcting a missed manual punch."
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.POSTAsync<CreateSessionEndpoint, CreateSessionRequest, SessionResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.TotalMinutes.ShouldBe(240);
        res.BranchId.ShouldBe(DefaultBranchId);
        res.EmployeeId.ShouldBe(DefaultEmployeeId);
        res.EmployeeName.ShouldNotBeNullOrWhiteSpace();
        res.CanEdit.ShouldBeTrue();
        rsp.Headers.ETag!.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        rsp.Headers.Location.ShouldNotBeNull();
        var (detailHttp, detail) =
            await client.GETAsync<GetSessionEndpoint, GetSessionRequest, SessionResponse>(new() { Id = res.Id });
        detailHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonSerializer.Serialize(res).ShouldBe(JsonSerializer.Serialize(detail));

        var session = await FindEntityAsync<AttendanceSession>(res.Id);
        session.ShouldNotBeNull();
        session.TotalMinutes.ShouldBe(240); // 4 hours

        var timesheet = await ExecuteDbContextAsync(async db =>
                            await db.TimeSheets.AsNoTracking()
                                    .FirstOrDefaultAsync(t => t.EmployeeId == DefaultEmployeeId && t.Date == date));
        timesheet.ShouldNotBeNull();
        timesheet.HoursWorked.ShouldBe(4m);
        timesheet.Status.ShouldBe(AttendanceStatus.Present);

        var audit = await ExecuteDbContextAsync(async db =>
                        await db.AuditLogs.AsNoTracking()
                                .FirstOrDefaultAsync(a => a.EntityId == res.Id.ToString()));
        audit.ShouldNotBeNull();
        audit.Summary?.ShouldContain("Manual punch added");
        audit.Changes?.ShouldContain("Correcting a missed manual punch.");
    }

    [Fact]
    public async Task CreateSession_ValidationFailure_ReturnsBadRequest()
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow);

        var req = new CreateSessionRequest
        {
            EmployeeId = DefaultEmployeeId,
            Date = date,
            CheckInTime = new(13, 0),
            CheckOutTime = new(9, 0), // CheckOut BEFORE CheckIn
            Reason = "Invalid punch test"
        };

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.POSTAsync<CreateSessionEndpoint, CreateSessionRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory, InlineData(0, null, false), InlineData(0, 4, false), InlineData(22, 6, true)]
    public async Task CreateSession_TimeOnlyJson_StoresBranchLocalTimesAsUtc(int start, int? end, bool overnight)
    {
        var date = new DateOnly(2026, 11, 6);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Branches.SingleAsync(b => b.Id == DefaultBranchId)).Timezone = "Asia/Kolkata";
            await db.SaveChangesAsync();
        });
        var req = new CreateSessionRequest
        {
            EmployeeId = DefaultEmployeeId, Date = date, CheckInTime = new(start, 0),
            CheckOutTime = end.HasValue ? new(end.Value, 0) : null,
            CheckOutDate = overnight ? date.AddDays(1) : null, Reason = "Missing punch"
        };
        var (http, response) = await CreateIdempotentClient()
                                   .POSTAsync<CreateSessionEndpoint, CreateSessionRequest, SessionResponse>(req);
        http.StatusCode.ShouldBe(HttpStatusCode.Created, await http.Content.ReadAsStringAsync());
        var session = await FindEntityAsync<AttendanceSession>(response.Id);
        session.ShouldNotBeNull();
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
        session.CheckIn.ShouldBe(TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(req.CheckInTime), zone));
        session.CheckOut.ShouldBe(
            req.CheckOutTime.HasValue
                ? TimeZoneInfo.ConvertTimeToUtc((req.CheckOutDate ?? date).ToDateTime(req.CheckOutTime.Value), zone)
                : null);
        session.Timezone.ShouldBe(zone.Id);
        session.TotalMinutes.ShouldBe(end.HasValue ? (overnight ? 8 : 4) * 60 : null);
    }

    [Theory, InlineData(""), InlineData("\"checkInTime\":null,"),
     InlineData("\"checkInTime\":\"2026-11-06T09:00:00Z\",")]
    public async Task CreateSession_MissingOrMalformedTime_ReturnsBadRequest(string timeProperty)
    {
        var client = CreateIdempotentClient();
        var url = client.GetTestUrlFor<CreateSessionEndpoint>(new CreateSessionRequest { CheckInTime = default }, true);
        var http = await client.PostAsync(
                       url,
                       new StringContent(
                           $$"""{"employeeId":"{{DefaultEmployeeId}}","date":"2026-11-06",{{timeProperty}}"reason":"Missing punch"}""",
                           Encoding.UTF8,
                           "application/json"));
        http.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ExecuteDbContextAsync(db => db.AttendanceSessions.CountAsync())).ShouldBe(0);
    }

    [Theory, InlineData(-1, 17), InlineData(0, 9), InlineData(1, null)]
    public async Task CreateSession_InvalidCheckoutDateOrTime_ReturnsBadRequest(int dayOffset, int? end)
    {
        var date = new DateOnly(2026, 11, 6);
        var input = new CreateSessionRequest
        {
            EmployeeId = DefaultEmployeeId, Date = date, CheckInTime = new(9, 0),
            CheckOutDate = date.AddDays(dayOffset), CheckOutTime = end.HasValue ? new(end.Value, 0) : null,
            Reason = "Invalid checkout"
        };
        var (http, _) = await CreateIdempotentClient()
                            .POSTAsync<CreateSessionEndpoint, CreateSessionRequest, EmptyResponse>(input);
        http.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ExecuteDbContextAsync(db => db.AttendanceSessions.CountAsync())).ShouldBe(0);
    }
}