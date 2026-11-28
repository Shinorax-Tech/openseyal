using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Timesheets;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Timesheets;

public class GetMyTimesheetsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetMyTimesheets_ReturnsOnlyOwnTimesheetsWithEnrichedHierarchy()
    {
        var myDate1 = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(200));
        var myDate2 = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(201));

        await ExecuteDbContextAsync(async db =>
        {
            await db.TimeSheets.AddRangeAsync(
                new TimeSheet
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    Date = myDate1,
                    HoursWorked = 8m,
                    Status = AttendanceStatus.Present
                },
                new TimeSheet
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    Date = myDate2,
                    HoursWorked = 4m,
                    Status = AttendanceStatus.Present
                });

            var otherUserId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = otherUserId,
                    ClerkId = $"c_{otherUserId:N}",
                    Email = $"other_ts_{otherUserId:N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });
            var otherEmp = new Employee
            {
                UserId = otherUserId,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(otherEmp);

            db.TimeSheets.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = otherEmp.Id,
                    Date = myDate1,
                    HoursWorked = 8m,
                    Status = AttendanceStatus.Present
                });

            await db.SaveChangesAsync();
        });

        var req = new GetMyTimesheetsRequest();
        var client = CreateClient();

        var (rsp, res) =
            await client.GETAsync<GetMyTimesheetsEndpoint, GetMyTimesheetsRequest, Paging<TimeSheetResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();

        var myRecords = res.Data.Where(t => t.Date == myDate1 || t.Date == myDate2).ToList();
        myRecords.Count.ShouldBe(2);
        myRecords.All(t => t.EmployeeId == DefaultEmployeeId).ShouldBeTrue();
        myRecords.All(t => t.BranchId == DefaultBranchId).ShouldBeTrue();
        myRecords.All(t => !string.IsNullOrEmpty(t.BranchName)).ShouldBeTrue();
        myRecords.All(t => !string.IsNullOrEmpty(t.EmployeeName)).ShouldBeTrue();
    }

    [Fact]
    public async Task GetMyTimesheets_NoEmployeeId_ReturnsForbidden()
    {
        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-EmployeeId", "none"); });
        var req = new GetMyTimesheetsRequest();

        var (rsp, _) = await client.GETAsync<GetMyTimesheetsEndpoint, GetMyTimesheetsRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}