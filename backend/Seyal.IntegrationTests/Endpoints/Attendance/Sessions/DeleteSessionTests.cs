using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Sessions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Sessions;

public class DeleteSessionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private static (DateOnly Wednesday, DateOnly Saturday, DateOnly HolidayDate) GetDeterministicDates()
        => (
               new(2026, 11, 4), // Wednesday (Normal Working Day)
               new(2026, 11, 7), // Saturday (Rest Day)
               new(2026, 11, 11) // Wednesday (Seeded Holiday)
           );

    [Fact]
    public async Task DeleteSession_SoftDeletes_RecalculatesTimesheetToAbsent_AndAudits()
    {
        var (wednesday, _, _) = GetDeterministicDates();

        var s1 = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = wednesday,
            CheckIn = wednesday.ToDateTime(new(9, 0), DateTimeKind.Utc), TotalMinutes = 120
        };
        var timesheet = new TimeSheet
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = wednesday, HoursWorked = 2m,
            Status = AttendanceStatus.Present
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(s1);
            db.TimeSheets.Add(timesheet);
            await db.SaveChangesAsync();
        });

        var req = new DeleteSessionRequest { Id = s1.Id };
        var client = CreateIdempotentClient(s1);

        var (rsp, _) = await client.DELETEAsync<DeleteSessionEndpoint, DeleteSessionRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Verify standard queries filter the soft-deleted entity out
        var active = await FindEntityAsync<AttendanceSession>(s1.Id);
        active.ShouldBeNull();

        // Verify soft-deleted rows still exist on unfiltered state with DeletedAt populated
        var softDeleted = await FindEntityAsync<AttendanceSession>(s1.Id, true);
        softDeleted.ShouldNotBeNull();
        softDeleted.DeletedAt.ShouldNotBeNull();

        var updatedTimesheet = await FindEntityAsync<TimeSheet>(timesheet.Id);
        updatedTimesheet.ShouldNotBeNull();
        updatedTimesheet.HoursWorked.ShouldBe(0m);
        updatedTimesheet.Status.ShouldBe(AttendanceStatus.Absent);

        var audit = await ExecuteDbContextAsync(async db =>
                        await db.AuditLogs.AsNoTracking().FirstOrDefaultAsync(a => a.EntityId == s1.Id.ToString()));
        audit.ShouldNotBeNull();
        audit.Summary?.ShouldContain("Manual punch deleted.");
    }

    [Fact]
    public async Task DeleteSession_OnRestDay_RollsTimesheetStatusBackToRestDay()
    {
        var (_, saturday, _) = GetDeterministicDates();

        var s1 = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = saturday,
            CheckIn = saturday.ToDateTime(new(9, 0), DateTimeKind.Utc),
            CheckOut = saturday.ToDateTime(new(17, 0), DateTimeKind.Utc),
            TotalMinutes = 480
        };
        var timesheet = new TimeSheet
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = saturday,
            HoursWorked = 8.00m,
            Status = AttendanceStatus.Present
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(s1);
            db.TimeSheets.Add(timesheet);
            await db.SaveChangesAsync();
        });

        var req = new DeleteSessionRequest { Id = s1.Id };
        var client = CreateIdempotentClient(s1);

        var (rsp, _) = await client.DELETEAsync<DeleteSessionEndpoint, DeleteSessionRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var updatedTimesheet = await FindEntityAsync<TimeSheet>(timesheet.Id);
        updatedTimesheet.ShouldNotBeNull();
        updatedTimesheet.HoursWorked.ShouldBe(0m);
        updatedTimesheet.Status.ShouldBe(AttendanceStatus.RestDay);
    }

    [Fact]
    public async Task DeleteSession_OnMandatoryHoliday_RollsTimesheetStatusBackToHoliday()
    {
        var (_, _, holidayDate) = GetDeterministicDates();

        var s1 = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = holidayDate,
            CheckIn = holidayDate.ToDateTime(new(9, 0), DateTimeKind.Utc),
            CheckOut = holidayDate.ToDateTime(new(17, 0), DateTimeKind.Utc),
            TotalMinutes = 480
        };
        var timesheet = new TimeSheet
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = holidayDate,
            HoursWorked = 8.00m,
            Status = AttendanceStatus.Present
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.PublicHolidays.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    Name = "Xmas Eve",
                    Date = holidayDate,
                    Type = PublicHolidayType.Mandatory
                });

            db.AttendanceSessions.Add(s1);
            db.TimeSheets.Add(timesheet);
            await db.SaveChangesAsync();
        });

        var req = new DeleteSessionRequest { Id = s1.Id };
        var client = CreateIdempotentClient(s1);

        var (rsp, _) = await client.DELETEAsync<DeleteSessionEndpoint, DeleteSessionRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var updatedTimesheet = await FindEntityAsync<TimeSheet>(timesheet.Id);
        updatedTimesheet.ShouldNotBeNull();
        updatedTimesheet.HoursWorked.ShouldBe(0m);
        updatedTimesheet.Status.ShouldBe(AttendanceStatus.Holiday);
    }
}