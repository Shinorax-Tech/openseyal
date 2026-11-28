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

public class GetTimesheetTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetTimesheet_SelfView_WithoutGlobalPermissions_SucceedsWithBranchAndDepartment()
    {
        var testDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(100));
        var dept = new Department
        {
            OrganizationId = DefaultOrganizationId,
            BranchId = DefaultBranchId,
            Name = "Core HR"
        };
        var timesheet = new TimeSheet
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = testDate,
            HoursWorked = 8m
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var emp = await db.Employees.Include(e => e.Assignments).SingleAsync(e => e.Id == DefaultEmployeeId);
            emp!.Assignments.Single().DepartmentId = dept.Id;
            emp.Assignments.Single().BranchId = DefaultBranchId;

            db.TimeSheets.Add(timesheet);
            await db.SaveChangesAsync();
        });

        var req = new GetTimesheetRequest { Id = timesheet.Id };
        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); });

        var (rsp, res) = await client.GETAsync<GetTimesheetEndpoint, GetTimesheetRequest, TimeSheetResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(timesheet.Id);
        res.EmployeeName.ShouldNotBeNullOrWhiteSpace();
        res.BranchId.ShouldBe(DefaultBranchId);
        res.BranchName.ShouldNotBeNull();
        res.DepartmentId.ShouldBe(dept.Id);
        res.DepartmentName.ShouldBe("Core HR");
        res.CanEdit.ShouldBeFalse();
        res.EditDenialReason.ShouldBe(TimesheetDenialCode.TimesheetEditForbidden);
    }

    [Fact]
    public async Task GetTimesheet_SupervisorView_WithoutGlobalPermissions_Succeeds()
    {
        var testDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(101));
        var timesheet = new TimeSheet
        {
            OrganizationId = DefaultOrganizationId,
            Date = testDate,
            HoursWorked = 8m
        };

        await ExecuteDbContextAsync(async db =>
        {
            var subUserId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = subUserId,
                    ClerkId = $"c_{subUserId:N}",
                    Email = $"sub_{subUserId:N}@t.com",
                    FirstName = "Sub",
                    LastName = "Worker",
                    OrganizationId = DefaultOrganizationId
                });
            var subEmp = new Employee
            {
                UserId = subUserId,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                Supervisors = [new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId }],
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(subEmp);
            await db.SaveChangesAsync();

            timesheet.EmployeeId = subEmp.Id;
            db.TimeSheets.Add(timesheet);
            await db.SaveChangesAsync();
        });

        var req = new GetTimesheetRequest { Id = timesheet.Id };
        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); });

        var (rsp, res) = await client.GETAsync<GetTimesheetEndpoint, GetTimesheetRequest, TimeSheetResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(timesheet.Id);
        res.EmployeeName.ShouldBe("Sub Worker");
        res.CanEdit.ShouldBeTrue();
        res.EditDenialReason.ShouldBeNull();
        res.BranchId.ShouldBe(DefaultBranchId);
    }

    [Fact]
    public async Task GetTimesheet_UnrelatedEmployeeView_WithoutGlobalPermissions_ReturnsNotFound()
    {
        var testDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(102));
        var timesheet = new TimeSheet
        {
            OrganizationId = DefaultOrganizationId,
            Date = testDate,
            HoursWorked = 8m
        };

        await ExecuteDbContextAsync(async db =>
        {
            var unUserId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = unUserId,
                    ClerkId = $"c_{unUserId:N}",
                    Email = $"un_{unUserId:N}@t.com",
                    OrganizationId = DefaultOrganizationId
                });
            var unEmp = new Employee
            {
                UserId = unUserId,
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
            db.Employees.Add(unEmp);
            await db.SaveChangesAsync();

            timesheet.EmployeeId = unEmp.Id;
            db.TimeSheets.Add(timesheet);
            await db.SaveChangesAsync();
        });

        var req = new GetTimesheetRequest { Id = timesheet.Id };
        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); });

        var (rsp, _) = await client.GETAsync<GetTimesheetEndpoint, GetTimesheetRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}