using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Sessions;
using Seyal.Features.Common;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Sessions;

public class BatchDeleteSessionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private static (DateOnly Wednesday, DateOnly Saturday) GetDeterministicDates()
        => (
               new(2026, 11, 4), // Wednesday (Normal Working Day)
               new(2026, 11, 7)  // Saturday (Rest Day)
           );

    [Fact]
    public async Task BatchDeleteSession_DeletesMultiple_RecalculatesTimesheets()
    {
        var (wednesday, _) = GetDeterministicDates();

        var s1 = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = wednesday,
            CheckIn = wednesday.ToDateTime(new(9, 0), DateTimeKind.Utc),
            CheckOut = wednesday.ToDateTime(new(10, 0), DateTimeKind.Utc), TotalMinutes = 60
        };
        var s2 = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = wednesday,
            CheckIn = wednesday.ToDateTime(new(11, 0), DateTimeKind.Utc),
            CheckOut = wednesday.ToDateTime(new(13, 0), DateTimeKind.Utc), TotalMinutes = 120
        };
        var timesheet = new TimeSheet
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = wednesday, HoursWorked = 3m
        };

        await ExecuteDbContextAsync(async db =>
        {
            await db.AttendanceSessions.AddRangeAsync(s1, s2);
            db.TimeSheets.Add(timesheet);
            await db.SaveChangesAsync();
        });

        var req = new BatchDeleteSessionRequest
        {
            Items =
            [
                new() { Id = s1.Id, IfMatch = s1.xmin.ToString() },
                new() { Id = s2.Id, IfMatch = s2.xmin.ToString() }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<BatchDeleteSessionEndpoint, BatchDeleteSessionRequest, BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Successful.Count.ShouldBe(2);

        var updatedTimesheet = await FindEntityAsync<TimeSheet>(timesheet.Id);
        updatedTimesheet.ShouldNotBeNull();
        updatedTimesheet.HoursWorked.ShouldBe(0m);

        // Soft-delete verification checklist for both deleted sessions
        (await FindEntityAsync<AttendanceSession>(s1.Id)).ShouldBeNull();
        (await FindEntityAsync<AttendanceSession>(s2.Id)).ShouldBeNull();

        var sd1 = await FindEntityAsync<AttendanceSession>(s1.Id, true);
        sd1.ShouldNotBeNull();
        sd1.DeletedAt.ShouldNotBeNull();

        var sd2 = await FindEntityAsync<AttendanceSession>(s2.Id, true);
        sd2.ShouldNotBeNull();
        sd2.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task BatchDeleteSession_OnRestDay_RollsStatusBackToRestDay()
    {
        var (_, saturday) = GetDeterministicDates();

        var s1 = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = saturday,
            CheckIn = saturday.ToDateTime(new(9, 0), DateTimeKind.Utc),
            CheckOut = saturday.ToDateTime(new(10, 0), DateTimeKind.Utc), TotalMinutes = 60
        };
        var s2 = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = saturday,
            CheckIn = saturday.ToDateTime(new(11, 0), DateTimeKind.Utc),
            CheckOut = saturday.ToDateTime(new(12, 0), DateTimeKind.Utc), TotalMinutes = 60
        };
        var timesheet = new TimeSheet
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = saturday,
            HoursWorked = 2.00m,
            Status = AttendanceStatus.Present
        };

        await ExecuteDbContextAsync(async db =>
        {
            await db.AttendanceSessions.AddRangeAsync(s1, s2);
            db.TimeSheets.Add(timesheet);
            await db.SaveChangesAsync();
        });

        var req = new BatchDeleteSessionRequest
        {
            Items =
            [
                new() { Id = s1.Id, IfMatch = s1.xmin.ToString() },
                new() { Id = s2.Id, IfMatch = s2.xmin.ToString() }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<BatchDeleteSessionEndpoint, BatchDeleteSessionRequest, BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Successful.Count.ShouldBe(2);

        var updatedTimesheet = await FindEntityAsync<TimeSheet>(timesheet.Id);
        updatedTimesheet.ShouldNotBeNull();
        updatedTimesheet.HoursWorked.ShouldBe(0m);
        updatedTimesheet.Status.ShouldBe(AttendanceStatus.RestDay);
    }
}