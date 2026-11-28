using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Timesheets;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Timesheets;

public class GenerateTimesheetsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private static (DateOnly Wednesday, DateOnly Saturday, DateOnly HolidayDate) GetDeterministicDates()
        => (
               new(2026, 11, 4), // Wednesday (Normal Working Day)
               new(2026, 11, 7), // Saturday (Rest Day)
               new(2026, 11, 11) // Wednesday (Holiday)
           );

    [Fact]
    public async Task GenerateTimesheets_EvaluatesAbsent_RestDay_AndHoliday_Successfully()
    {
        var (wednesday, saturday, holidayDate) = GetDeterministicDates();

        await ExecuteDbContextAsync(async db =>
        {
            // Seed a mandatory public holiday for the organization
            var holiday = new PublicHoliday
            {
                OrganizationId = DefaultOrganizationId,
                Name = "Veterans Day Override",
                Date = holidayDate,
                Type = PublicHolidayType.Mandatory
            };
            db.PublicHolidays.Add(holiday);
            await db.SaveChangesAsync();
        });

        // Generate for Wednesday -> Expect: ABSENT
        var reqWed = new GenerateTimesheetsRequest { Date = wednesday };
        var (rspWed, resWed) = await CreateIdempotentClient()
                                   .POSTAsync<GenerateTimesheetsEndpoint, GenerateTimesheetsRequest,
                                       GenerateTimesheetsResponse>(reqWed);

        rspWed.StatusCode.ShouldBe(HttpStatusCode.OK);
        resWed.ShouldNotBeNull();
        resWed.GeneratedCount.ShouldBe(1);

        // Generate for Saturday -> Expect: RestDay
        var reqSat = new GenerateTimesheetsRequest { Date = saturday };
        var (rspSat, resSat) = await CreateIdempotentClient()
                                   .POSTAsync<GenerateTimesheetsEndpoint, GenerateTimesheetsRequest,
                                       GenerateTimesheetsResponse>(reqSat);

        rspSat.StatusCode.ShouldBe(HttpStatusCode.OK);
        resSat.ShouldNotBeNull();
        resSat.GeneratedCount.ShouldBe(1);

        // Generate for declared Mandatory Holiday -> Expect: Holiday
        var reqHol = new GenerateTimesheetsRequest { Date = holidayDate };
        var (rspHol, resHol) = await CreateIdempotentClient()
                                   .POSTAsync<GenerateTimesheetsEndpoint, GenerateTimesheetsRequest,
                                       GenerateTimesheetsResponse>(reqHol);

        rspHol.StatusCode.ShouldBe(HttpStatusCode.OK);
        resHol.ShouldNotBeNull();
        resHol.GeneratedCount.ShouldBe(1);

        var timesheetWed = await ExecuteDbContextAsync(async db =>
                               await db.TimeSheets.IgnoreQueryFilters().AsNoTracking()
                                       .FirstAsync(t => t.EmployeeId == DefaultEmployeeId && t.Date == wednesday));
        timesheetWed.Status.ShouldBe(AttendanceStatus.Absent);
        timesheetWed.HoursWorked.ShouldBe(0m);

        var timesheetSat = await ExecuteDbContextAsync(async db =>
                               await db.TimeSheets.IgnoreQueryFilters().AsNoTracking()
                                       .FirstAsync(t => t.EmployeeId == DefaultEmployeeId && t.Date == saturday));
        timesheetSat.Status.ShouldBe(AttendanceStatus.RestDay);

        var timesheetHol = await ExecuteDbContextAsync(async db =>
                               await db.TimeSheets.IgnoreQueryFilters().AsNoTracking()
                                       .FirstAsync(t => t.EmployeeId == DefaultEmployeeId && t.Date == holidayDate));
        timesheetHol.Status.ShouldBe(AttendanceStatus.Holiday);
    }

    [Fact]
    public async Task GenerateTimesheets_EmployeeAlreadyHasTimesheet_SkipsGeneration()
    {
        var (wednesday, _, _) = GetDeterministicDates();

        await ExecuteDbContextAsync(async db =>
        {
            db.TimeSheets.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    Date = wednesday,
                    HoursWorked = 8.00m,
                    Status = AttendanceStatus.Present
                });
            await db.SaveChangesAsync();
        });

        var req = new GenerateTimesheetsRequest { Date = wednesday };
        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<GenerateTimesheetsEndpoint, GenerateTimesheetsRequest, GenerateTimesheetsResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.GeneratedCount.ShouldBe(0);
    }
}