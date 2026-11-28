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

public class GetTimesheetsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetTimesheets_SupervisorView_WithoutGlobalPermissions_FiltersImplicitly()
    {
        var subUserId = Guid.NewGuid();
        var unUserId = Guid.NewGuid();
        var filterDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(1));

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

        await ExecuteDbContextAsync(async db =>
        {
            db.Users.Add(
                new()
                {
                    Id = subUserId,
                    ClerkId = $"c_{subUserId:N}",
                    Email = $"sub_{subUserId:N}@t.com",
                    FirstName = "Sub",
                    LastName = "Emp",
                    OrganizationId = DefaultOrganizationId
                });
            db.Employees.Add(subEmp);

            db.Users.Add(
                new()
                {
                    Id = unUserId,
                    ClerkId = $"c_{unUserId:N}",
                    Email = $"un_{unUserId:N}@t.com",
                    OrganizationId = DefaultOrganizationId
                });
            db.Employees.Add(unEmp);

            await db.SaveChangesAsync();

            await db.TimeSheets.AddRangeAsync(
                new TimeSheet
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = subEmp.Id, Date = filterDate, HoursWorked = 8m
                },
                new TimeSheet
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = unEmp.Id, Date = filterDate, HoursWorked = 8m
                });
            await db.SaveChangesAsync();
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        });

        var req = new GetTimesheetsRequest { Filter = $"Date={filterDate:yyyy-MM-dd}" };

        var (rsp, res) =
            await client.GETAsync<GetTimesheetsEndpoint, GetTimesheetsRequest, Paging<TimeSheetResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);

        var sheet = res.Data.First();
        sheet.EmployeeId.ShouldBe(subEmp.Id);
        sheet.CanEdit.ShouldBeTrue();
        sheet.EditDenialReason.ShouldBeNull();
        sheet.EmployeeName.ShouldBe("Sub Emp");
        sheet.BranchId.ShouldBe(DefaultBranchId);
        sheet.BranchName.ShouldNotBeNull();
    }

    [Fact]
    public async Task GetTimesheets_FilteringAndProjection_WithGlobalPermissions_Succeeds()
    {
        var dept = new Department
        {
            OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = $"ProjDept_{Guid.NewGuid():N}"
        };
        var userId = Guid.NewGuid();
        var emp = new Employee
        {
            UserId = userId,
            OrganizationId = DefaultOrganizationId,
            EmployeeCode = "EMP-TS-001",
            Status = EmployeeStatus.Active,
            Assignments =
            [
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId,
                    DepartmentId = dept.Id
                }
            ]
        };
        var targetDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(2));

        await ExecuteDbContextAsync(async db =>
        {
            db.Departments.Add(dept);

            db.Users.Add(
                new()
                {
                    Id = userId,
                    ClerkId = $"c_{userId:N}",
                    Email = $"u_{userId:N}@t.com",
                    FirstName = "Jane",
                    LastName = "Doe",
                    OrganizationId = DefaultOrganizationId
                });
            db.Employees.Add(emp);

            await db.SaveChangesAsync();

            db.TimeSheets.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = emp.Id,
                    Date = targetDate,
                    HoursWorked = 7.5m,
                    Status = AttendanceStatus.Present
                });
            await db.SaveChangesAsync();
        });

        var client = CreateClient();
        var req = new GetTimesheetsRequest { Filter = $"Date={targetDate:yyyy-MM-dd},Status=Present" };

        var (rsp, res) =
            await client.GETAsync<GetTimesheetsEndpoint, GetTimesheetsRequest, Paging<TimeSheetResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);

        var record = res.Data.First();
        record.EmployeeName.ShouldBe("Jane Doe");
        record.EmployeeCode.ShouldBe("EMP-TS-001");
        record.BranchId.ShouldBe(DefaultBranchId);
        record.BranchName.ShouldNotBeNull();
        record.DepartmentId.ShouldBe(dept.Id);
        record.DepartmentName.ShouldBe(dept.Name);
        record.HoursWorked.ShouldBe(7.5m);
        record.CanEdit.ShouldBeTrue();
    }

    [Fact]
    public async Task GetTimesheets_FilteringByEmployeeCode_Succeeds()
    {
        var targetDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(4));
        var userId1 = Guid.NewGuid();
        var userId2 = Guid.NewGuid();
        var emp1 = new Employee
        {
            UserId = userId1,
            OrganizationId = DefaultOrganizationId,
            EmployeeCode = "TS-CODE-10",
            Status = EmployeeStatus.Active,
            Assignments =
            [
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                }
            ]
        };
        var emp2 = new Employee
        {
            UserId = userId2,
            OrganizationId = DefaultOrganizationId,
            EmployeeCode = "TS-CODE-20",
            Status = EmployeeStatus.Active,
            Assignments =
            [
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                }
            ]
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.Users.AddRange(
                new()
                {
                    Id = userId1,
                    ClerkId = $"c_{userId1:N}",
                    Email = $"ts1_{userId1:N}@t.com",
                    FirstName = "First",
                    LastName = "Emp",
                    OrganizationId = DefaultOrganizationId
                },
                new()
                {
                    Id = userId2,
                    ClerkId = $"c_{userId2:N}",
                    Email = $"ts2_{userId2:N}@t.com",
                    FirstName = "Second",
                    LastName = "Emp",
                    OrganizationId = DefaultOrganizationId
                });
            db.Employees.AddRange(emp1, emp2);
            db.TimeSheets.AddRange(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = emp1.Id, Date = targetDate, HoursWorked = 8m
                },
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = emp2.Id, Date = targetDate, HoursWorked = 8m
                });
            await db.SaveChangesAsync();
        });

        var client = CreateClient();
        var req = new GetTimesheetsRequest { Filter = "EmployeeCode=TS-CODE-10" };
        var (rsp, res) =
            await client.GETAsync<GetTimesheetsEndpoint, GetTimesheetsRequest, Paging<TimeSheetResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);

        var first = res.Data.First();
        first.EmployeeCode.ShouldBe("TS-CODE-10");
        first.EmployeeId.ShouldBe(emp1.Id);
        first.BranchId.ShouldBe(DefaultBranchId);
    }

    [Fact]
    public async Task GetTimesheets_IncludeDeleted_RespectsFlag()
    {
        var targetDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(3));

        await ExecuteDbContextAsync(async db =>
        {
            db.TimeSheets.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    Date = targetDate,
                    HoursWorked = 5m,
                    DeletedAt = DateTime.UtcNow
                });
            await db.SaveChangesAsync();
        });

        var client = CreateClient();

        var reqActive = new GetTimesheetsRequest { Filter = $"Date={targetDate:yyyy-MM-dd}" };
        var (rspActive, resActive) =
            await client.GETAsync<GetTimesheetsEndpoint, GetTimesheetsRequest, Paging<TimeSheetResponse>>(reqActive);

        rspActive.StatusCode.ShouldBe(HttpStatusCode.OK);
        resActive.ShouldNotBeNull();
        resActive.Data.Count().ShouldBe(0);

        var reqDeleted = new GetTimesheetsRequest { Filter = $"Date={targetDate:yyyy-MM-dd}", IncludeDeleted = true };
        var (rspDeleted, resDeleted) =
            await client.GETAsync<GetTimesheetsEndpoint, GetTimesheetsRequest, Paging<TimeSheetResponse>>(reqDeleted);

        rspDeleted.StatusCode.ShouldBe(HttpStatusCode.OK);
        resDeleted.ShouldNotBeNull();
        resDeleted.Data.Count().ShouldBe(1);
        resDeleted.Data.Single().CanEdit.ShouldBeFalse();
        resDeleted.Data.Single().EditDenialReason.ShouldBe(TimesheetDenialCode.RecordDeleted);
    }
}