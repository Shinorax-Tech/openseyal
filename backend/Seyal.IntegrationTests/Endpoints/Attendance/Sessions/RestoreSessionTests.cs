using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.Sessions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Sessions;

public class RestoreSessionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task RestoreSession_Undeletes_RecalculatesTimesheet_AndAudits()
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(18));

        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = date,
            CheckIn = DateTime.UtcNow,
            CheckOut = DateTime.UtcNow.AddHours(2),
            TotalMinutes = 120,
            DeletedAt = DateTime.UtcNow
        };
        var timesheet = new TimeSheet
            { OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = date, HoursWorked = 0m };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(session);
            db.TimeSheets.Add(timesheet);
            await db.SaveChangesAsync();
        });

        var req = new RestoreSessionRequest { Id = session.Id };
        var client = CreateIdempotentClient(session.xmin.ToString());

        var (rsp, _) = await client.POSTAsync<RestoreSessionEndpoint, RestoreSessionRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var restored = await FindEntityAsync<AttendanceSession>(session.Id);
        restored.ShouldNotBeNull();
        restored.DeletedAt.ShouldBeNull();

        var updatedTimesheet = await FindEntityAsync<TimeSheet>(timesheet.Id);
        updatedTimesheet.ShouldNotBeNull();
        updatedTimesheet.HoursWorked.ShouldBe(2m);

        var audit = await ExecuteDbContextAsync(async db =>
                        await db.AuditLogs.FirstOrDefaultAsync(a => a.EntityId == session.Id.ToString()));
        audit.ShouldNotBeNull();
        audit.Summary?.ShouldContain("Manual punch restored.");
    }
}