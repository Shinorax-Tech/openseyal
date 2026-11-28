using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Timesheets;
using Seyal.Features.Common;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Timesheets;

public class UpdateTimeSheetTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(false), InlineData(true)]
    public async Task CapabilitiesAgreeWithMutation_ForSelfAndDirectReport(bool directReport)
    {
        var sheet = new TimeSheet
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
            Date = new(2026, 1, 13), HoursWorked = 8m
        };
        await ExecuteDbContextAsync(async db =>
        {
            if (directReport)
            {
                var branch = new Branch
                    { OrganizationId = DefaultOrganizationId, Name = "Other branch", Code = "OTHER" };
                var user = new User
                {
                    OrganizationId = DefaultOrganizationId, ClerkId = Guid.NewGuid().ToString(),
                    Email = $"{Guid.NewGuid():N}@test.com", FirstName = "Report", LastName = "Employee"
                };
                var employee = new Employee
                {
                    OrganizationId = DefaultOrganizationId,
                    UserId = user.Id,
                    JoinedAt = new(2010, 1, 1),
                    Supervisors = [new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId }],
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = new(2010, 1, 1),
                            BranchId = branch.Id
                        }
                    ]
                };
                db.Branches.Add(branch);
                db.Users.Add(user);
                db.Employees.Add(employee);
                await db.SaveChangesAsync();
                sheet.EmployeeId = employee.Id;
            }
            db.TimeSheets.Add(sheet);
            await db.SaveChangesAsync();
        });
        var client = CreateIdempotentClient();
        client.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        var (get, read) =
            await client
                .GETAsync<GetTimesheetEndpoint, GetTimesheetRequest, TimeSheetResponse>(new() { Id = sheet.Id });
        get.StatusCode.ShouldBe(HttpStatusCode.OK);
        read.CanEdit.ShouldBe(directReport);
        var (patch, updated) =
            await client.PATCHAsync<UpdateTimeSheetEndpoint, UpdateTimeSheetRequest, TimeSheetResponse>(
                new()
                {
                    Id = sheet.Id, IfMatch = ConcurrencyTokenHelper.ToHeader(read.ConcurrencyToken),
                    Status = AttendanceStatus.Present, HoursObserved = 7m
                });
        patch.StatusCode.ShouldBe(directReport ? HttpStatusCode.OK : HttpStatusCode.NotFound);

        if (directReport)
        {
            updated.CanEdit.ShouldBeTrue();
            updated.EditDenialReason.ShouldBeNull();
            (await FindEntityAsync<TimeSheet>(sheet.Id))!.HoursObserved.ShouldBe(7m);
        }
    }

    [Fact]
    public async Task UpdateTimeSheet_ValidRequest_UpdatesAndAudits()
    {
        var testDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(110));
        var timesheet = new TimeSheet
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = testDate,
            HoursWorked = 8m,
            Status = AttendanceStatus.Pending
        };

        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            db.TimeSheets.Add(timesheet);
            await db.SaveChangesAsync();

            var freshTs = await db.TimeSheets.AsNoTracking().FirstAsync(t => t.Id == timesheet.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshTs.xmin);
        });

        var req = new UpdateTimeSheetRequest
        {
            Id = timesheet.Id,
            Status = AttendanceStatus.Present,
            HoursObserved = 7.5m
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, response) =
            await client.PATCHAsync<UpdateTimeSheetEndpoint, UpdateTimeSheetRequest, TimeSheetResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.ShouldNotBeNull();
        response!.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();

        var updatedTs = await FindEntityAsync<TimeSheet>(timesheet.Id);
        updatedTs.ShouldNotBeNull();
        updatedTs.Status.ShouldBe(AttendanceStatus.Present);
        updatedTs.HoursObserved.ShouldBe(7.5m);

        var audit = await ExecuteDbContextAsync(async db =>
                        await db.AuditLogs.FirstOrDefaultAsync(a =>
                            a.EntityId == timesheet.Id.ToString() && a.EntityType == nameof(TimeSheet)));
        audit.ShouldNotBeNull();
        audit.Summary?.ShouldContain("Timesheet Override");
    }

    [Fact]
    public async Task UpdateTimeSheet_InvalidValidation_ReturnsBadRequest()
    {
        var testDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(111));
        var timesheet = new TimeSheet
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = testDate, HoursWorked = 8m
        };

        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            db.TimeSheets.Add(timesheet);
            await db.SaveChangesAsync();

            var freshTs = await db.TimeSheets.AsNoTracking().FirstAsync(t => t.Id == timesheet.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshTs.xmin);
        });

        var req = new UpdateTimeSheetRequest
        {
            Id = timesheet.Id,
            Status = AttendanceStatus.Present,
            HoursObserved = -5m // Invalid negative hours
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, _) = await client.PATCHAsync<UpdateTimeSheetEndpoint, UpdateTimeSheetRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UpdateTimeSheet_ConcurrencyMismatch_ReturnsPreconditionFailed()
    {
        var testDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(112));
        var timesheet = new TimeSheet
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = testDate, HoursWorked = 8m
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.TimeSheets.Add(timesheet);
            await db.SaveChangesAsync();
        });

        var invalidIfMatch = ConcurrencyTokenHelper.ToHeader(999999);

        var req = new UpdateTimeSheetRequest
        {
            Id = timesheet.Id,
            Status = AttendanceStatus.Present
        };

        var client = CreateIdempotentClient(invalidIfMatch);

        var (rsp, _) = await client.PATCHAsync<UpdateTimeSheetEndpoint, UpdateTimeSheetRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }
}