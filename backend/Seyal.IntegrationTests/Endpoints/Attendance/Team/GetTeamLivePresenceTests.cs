using System.Net;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Team;
using Seyal.IntegrationTests.Endpoints.Attendance.Wfh;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Team;

public class GetTeamLivePresenceTests(SeyalAppFixture app)
    : WfhTestBase(app)
{
    [Fact]
    public async Task HistoricalApprovedWfhNoShowUsesGeneratedTimesheetStatus()
    {
        var targetDate = Today.AddDays(-1);
        await SeedRequestAsync(RequestStatus.Approved, targetDate);
        await ExecuteDbContextAsync(async db =>
        {
            var employee = await db.Employees.SingleAsync(e => e.Id == DefaultEmployeeId);
            employee.JoinedAt = targetDate.AddDays(-1);
            db.TimeSheets.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    Date = targetDate,
                    Status = AttendanceStatus.Absent
                });
            await db.SaveChangesAsync();
        });

        var request = new GetTeamLivePresenceRequest
        {
            Date = targetDate,
            Filter = $"EmployeeId={DefaultEmployeeId}"
        };

        var (response, result) = await CreateClient()
                                     .GETAsync<GetTeamLivePresenceEndpoint, GetTeamLivePresenceRequest,
                                         Paging<TeamLivePresenceResponse>>(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.Data.Single().Status.ShouldBe(AttendanceStatus.Absent);
    }

    [Fact]
    public async Task GetTeamLivePresence_WithGlobalPermission_ReturnsComprehensivePresenceData()
    {
        var targetDate = new DateOnly(2026, 11, 15);
        var checkInTime = new DateTime(2026, 11, 15, 9, 0, 0, DateTimeKind.Utc);
        var branchId = Guid.NewGuid();
        var deptId = Guid.NewGuid();
        var shiftId = Guid.NewGuid();
        var testEmpId = Guid.NewGuid();
        var testUserId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
            {
                Id = branchId,
                OrganizationId = DefaultOrganizationId,
                Name = "Live Branch",
                Code = "LVBR",
                IsHq = false
            };
            var policy = new AttendancePolicy
            {
                OrganizationId = DefaultOrganizationId,
                BranchId = branchId,
                FullDayHours = 8m,
                HalfDayHours = 4m,
                TrackingMode = LocationTrackingMode.Continuous
            };
            var dept = new Department
            {
                Id = deptId,
                OrganizationId = DefaultOrganizationId,
                BranchId = branchId,
                Name = "Live Dept"
            };
            var shift = new Shift
            {
                Id = shiftId,
                OrganizationId = DefaultOrganizationId,
                Name = "General Morning",
                StartTime = new(9, 0),
                EndTime = new(17, 0)
            };
            db.Branches.Add(branch);
            db.AttendancePolicies.Add(policy);
            db.Departments.Add(dept);
            db.Shifts.Add(shift);

            var user = new User
            {
                Id = testUserId,
                ClerkId = $"clerk_{testUserId:N}",
                Email = "live_emp@test.com",
                FirstName = "Live",
                LastName = "Employee",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            var employee = new Employee
            {
                Id = testEmpId,
                UserId = testUserId,
                OrganizationId = DefaultOrganizationId,
                EmployeeCode = "EMP-LIVE-01",
                Status = EmployeeStatus.Active,
                JoinedAt = targetDate.AddMonths(-3),
                DateOfBirth = targetDate.AddYears(-28),
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = targetDate.AddMonths(-3),
                        BranchId = branchId,
                        DepartmentId = deptId, ShiftId = shiftId
                    }
                ]
            };
            db.Employees.Add(employee);

            var profileImage = new ProfileImage
            {
                EmployeeId = testEmpId,
                Type = ImageType.Employee,
                ObjectKey = "public/employees/live-avatar.png"
            };
            db.ProfileImages.Add(profileImage);

            var session = new AttendanceSession
            {
                Id = sessionId,
                OrganizationId = DefaultOrganizationId,
                EmployeeId = testEmpId,
                Date = targetDate,
                CheckIn = checkInTime,
                CheckOut = null,
                CheckInLocation = new(77.5946, 12.9716) { SRID = 4326 }
            };
            db.AttendanceSessions.Add(session);

            var timesheet = new TimeSheet
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = testEmpId,
                Date = targetDate,
                HoursWorked = 3.5m,
                HoursObserved = 4.0m,
                Status = AttendanceStatus.Present
            };
            db.TimeSheets.Add(timesheet);

            await db.SaveChangesAsync();
        });

        var client = CreateClient();
        var req = new GetTeamLivePresenceRequest
        {
            Date = targetDate,
            Filter = $"EmployeeId={testEmpId}"
        };

        var (rsp, res) =
            await client
                .GETAsync<GetTeamLivePresenceEndpoint, GetTeamLivePresenceRequest, Paging<TeamLivePresenceResponse>>(
                    req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);

        var item = res.Data.Single();
        item.EmployeeId.ShouldBe(testEmpId);
        item.EmployeeCode.ShouldBe("EMP-LIVE-01");
        item.EmployeeName.ShouldBe("Live Employee");
        item.ProfileImageUrl.ShouldNotBeNull();
        item.ProfileImageUrl.ShouldEndWith("public/employees/live-avatar.png");
        item.BranchId.ShouldBe(branchId);
        item.BranchName.ShouldBe("Live Branch");
        item.DepartmentId.ShouldBe(deptId);
        item.DepartmentName.ShouldBe("Live Dept");
        item.ShiftName.ShouldBe("General Morning");
        item.ShiftStartTime.ShouldBe(new(9, 0));
        item.ShiftEndTime.ShouldBe(new(17, 0));
        item.IsClockedIn.ShouldBeTrue();
        item.ActiveSessionId.ShouldBe(sessionId);
        item.FirstCheckInToday.ShouldBe(checkInTime);
        item.LastCheckOutToday.ShouldBeNull();
        item.TotalHoursWorkedToday.ShouldBe(3.5m);
        item.HoursObservedToday.ShouldBe(4.0m);
        item.Status.ShouldBe(AttendanceStatus.Present);
        item.TrackingMode.ShouldBe(LocationTrackingMode.Continuous);
        item.HasGpsRoute.ShouldBeTrue();
    }

    [Fact]
    public async Task GetTeamLivePresence_AsSupervisorWithoutGlobalPermission_FiltersToSelfAndSubordinates()
    {
        var targetDate = new DateOnly(2026, 11, 16);
        var subEmpId = Guid.NewGuid();
        var unrelatedEmpId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var subUser = new User
            {
                Id = Guid.NewGuid(),
                ClerkId = $"c_{Guid.NewGuid():N}",
                Email = $"sub_live_{Guid.NewGuid():N}@test.com",
                FirstName = "Sub",
                LastName = "User",
                OrganizationId = DefaultOrganizationId
            };
            var unrelatedUser = new User
            {
                Id = Guid.NewGuid(),
                ClerkId = $"c_{Guid.NewGuid():N}",
                Email = $"unrel_live_{Guid.NewGuid():N}@test.com",
                FirstName = "Unrelated",
                LastName = "User",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.AddRange(subUser, unrelatedUser);

            var subEmp = new Employee
            {
                Id = subEmpId,
                UserId = subUser.Id,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                Supervisors = [new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId }],
                JoinedAt = targetDate.AddMonths(-1),
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = targetDate.AddMonths(-1),
                        BranchId = DefaultBranchId
                    }
                ]
            };
            var unrelatedEmp = new Employee
            {
                Id = unrelatedEmpId,
                UserId = unrelatedUser.Id,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                JoinedAt = targetDate.AddMonths(-1),
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = targetDate.AddMonths(-1),
                        BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.AddRange(subEmp, unrelatedEmp);

            await db.SaveChangesAsync();
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        });

        var req = new GetTeamLivePresenceRequest { Date = targetDate };
        var (rsp, res) =
            await client
                .GETAsync<GetTeamLivePresenceEndpoint, GetTeamLivePresenceRequest, Paging<TeamLivePresenceResponse>>(
                    req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();

        var returnedIds = res.Data.Select(x => x.EmployeeId).ToList();
        returnedIds.ShouldContain(DefaultEmployeeId);
        returnedIds.ShouldContain(subEmpId);
        returnedIds.ShouldNotContain(unrelatedEmpId);
    }

    [Fact]
    public async Task GetTeamLivePresence_ExcludesEmployeesNotActiveOnTargetDate()
    {
        var targetDate = new DateOnly(2026, 11, 17);
        var futureJoinEmpId = Guid.NewGuid();
        var pastExitEmpId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var u1 = new User
            {
                Id = Guid.NewGuid(),
                ClerkId = $"c_{Guid.NewGuid():N}",
                Email = $"future_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            var u2 = new User
            {
                Id = Guid.NewGuid(),
                ClerkId = $"c_{Guid.NewGuid():N}",
                Email = $"exited_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.AddRange(u1, u2);

            var futureEmp = new Employee
            {
                Id = futureJoinEmpId,
                UserId = u1.Id,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                JoinedAt = targetDate.AddDays(5),
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = targetDate.AddDays(5),
                        BranchId = DefaultBranchId
                    }
                ]
            };
            var exitedEmp = new Employee
            {
                Id = pastExitEmpId,
                UserId = u2.Id,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Separated,
                JoinedAt = targetDate.AddMonths(-6),
                ExitDate = targetDate.AddDays(-2),
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = targetDate.AddMonths(-6),
                        BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.AddRange(futureEmp, exitedEmp);

            await db.SaveChangesAsync();
        });

        var client = CreateClient();
        var req = new GetTeamLivePresenceRequest { Date = targetDate };

        var (rsp, res) =
            await client
                .GETAsync<GetTeamLivePresenceEndpoint, GetTeamLivePresenceRequest, Paging<TeamLivePresenceResponse>>(
                    req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Any(e => e.EmployeeId == futureJoinEmpId).ShouldBeFalse();
        res.Data.Any(e => e.EmployeeId == pastExitEmpId).ShouldBeFalse();
    }

    [Fact]
    public async Task GetTeamLivePresence_WithoutEmployeeClaim_ReturnsForbidden()
    {
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Remove("X-Test-EmployeeId");
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", "none");
        });

        var (rsp, _) =
            await client.GETAsync<GetTeamLivePresenceEndpoint, GetTeamLivePresenceRequest, EmptyResponse>(new());

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}