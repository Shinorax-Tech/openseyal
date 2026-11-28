using System.Net;
using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Moq;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Sessions;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using StackExchange.Redis;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Sessions;

public class ManagerClockOutTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private async Task<Employee> CreateTargetEmployeeAsync(Guid? branchId = null, Guid? supervisorId = null)
    {
        var targetBranch = branchId ?? DefaultBranchId;

        return await ExecuteDbContextAsync(async db =>
        {
            var emp = new Employee
            {
                OrganizationId = DefaultOrganizationId,
                JoinedAt = new(2020, 1, 1),
                DateOfBirth = new(1995, 1, 1),
                Status = EmployeeStatus.Active,
                User = new()
                {
                    OrganizationId = DefaultOrganizationId,
                    ClerkId = $"c_{Guid.NewGuid():N}",
                    Email = $"{Guid.NewGuid():N}@test.com",
                    FirstName = "Target",
                    LastName = "Worker"
                },
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId,
                        EffectiveFrom = new(2020, 1, 1),
                        BranchId = targetBranch
                    }
                ]
            };

            if (supervisorId.HasValue)
            {
                emp.Supervisors.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId,
                        SupervisorId = supervisorId.Value
                    });
            }

            db.Employees.Add(emp);
            await db.SaveChangesAsync();

            return emp;
        });
    }

    [Fact]
    public async Task ManagerClockOut_ClockOutNow_ClosesSessionAndRecalculatesTimesheet()
    {
        var target = await CreateTargetEmployeeAsync();
        var date = DateOnly.FromDateTime(DateTime.UtcNow);
        var checkIn = DateTime.UtcNow.AddHours(-4);

        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = target.Id,
            Date = date,
            CheckIn = checkIn,
            Timezone = "UTC"
        };
        var timesheet = new TimeSheet
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = target.Id,
            Date = date,
            Status = AttendanceStatus.Present,
            HoursWorked = 0m
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(session);
            db.TimeSheets.Add(timesheet);
            await db.SaveChangesAsync();
        });

        RedisDbMock.Setup(db => db.SortedSetRemoveAsync(
            "seyal:route_sessions",
            session.Id.ToString(),
            CommandFlags.None)).ReturnsAsync(true);

        var token = await GetConcurrencyTokenAsync<AttendanceSession>(session.Id);
        var client = CreateIdempotentClient(token);

        var req = new ManagerClockOutRequest
        {
            Id = session.Id,
            Reason = "Manager closing shift at end of day"
        };

        var (rsp, response) =
            await client.POSTAsync<ManagerClockOutEndpoint, ManagerClockOutRequest, SessionResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.ShouldNotBeNull();
        response.CheckOut.ShouldNotBeNull();
        response.TotalMinutes.ShouldNotBeNull();
        response.TotalMinutes.Value.ShouldBeGreaterThan(230);
        response.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();

        var updatedSession = await FindEntityAsync<AttendanceSession>(session.Id);
        updatedSession.ShouldNotBeNull();
        updatedSession.CheckOut.ShouldNotBeNull();
        updatedSession.CheckOutLocation.ShouldBeNull();

        var updatedTimesheet = await FindEntityAsync<TimeSheet>(timesheet.Id);
        updatedTimesheet.ShouldNotBeNull();
        updatedTimesheet.HoursWorked.ShouldBeGreaterThan(3.8m);

        var audit = await ExecuteDbContextAsync(async db =>
                        await db.AuditLogs.AsNoTracking()
                                .FirstOrDefaultAsync(a => a.EntityId == session.Id.ToString()));
        audit.ShouldNotBeNull();
        audit.Summary?.ShouldContain("Manager clock-out");

        RedisDbMock.Verify(
            db => db.SortedSetRemoveAsync("seyal:route_sessions", session.Id.ToString(), CommandFlags.None),
            Times.Once);
    }

    [Fact]
    public async Task ManagerClockOut_BackdatedBranchLocalTime_ConvertsUsingBranchTimezone()
    {
        var kolkataBranch = new Branch
        {
            OrganizationId = DefaultOrganizationId,
            Name = "Kolkata Branch",
            Code = "KOL",
            Timezone = "Asia/Kolkata"
        };
        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(kolkataBranch);
            await db.SaveChangesAsync();
        });

        var target = await CreateTargetEmployeeAsync(kolkataBranch.Id);
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-5));

        // In Asia/Kolkata (UTC+05:30), 09:00 local is 03:30 UTC
        var checkInUtc = date.ToDateTime(new(3, 30), DateTimeKind.Utc);

        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = target.Id,
            BranchId = kolkataBranch.Id,
            Date = date,
            CheckIn = checkInUtc,
            Timezone = "Asia/Kolkata"
        };
        var timesheet = new TimeSheet
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = target.Id,
            Date = date,
            Status = AttendanceStatus.Present,
            HoursWorked = 0m
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(session);
            db.TimeSheets.Add(timesheet);
            await db.SaveChangesAsync();
        });

        var token = await GetConcurrencyTokenAsync<AttendanceSession>(session.Id);
        var client = CreateIdempotentClient(token);

        // Clock out at 17:30 local time in Asia/Kolkata (= 12:00 UTC) -> 8.5 hours = 510 minutes
        var req = new ManagerClockOutRequest
        {
            Id = session.Id,
            Reason = "Left at 5:30 PM local",
            CheckOutTime = new TimeOnly(17, 30),
            CheckOutDate = date
        };

        var (rsp, response) =
            await client.POSTAsync<ManagerClockOutEndpoint, ManagerClockOutRequest, SessionResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.ShouldNotBeNull();
        response.CheckOut.ShouldBe(date.ToDateTime(new(12, 0), DateTimeKind.Utc));
        response.TotalMinutes.ShouldBe(510);

        var updatedTimesheet = await FindEntityAsync<TimeSheet>(timesheet.Id);
        updatedTimesheet.ShouldNotBeNull();
        updatedTimesheet.HoursWorked.ShouldBe(8.5m);
    }

    [Fact]
    public async Task ManagerClockOut_SupervisorWithoutManagePermission_Succeeds()
    {
        // Target employee reports directly to DefaultEmployeeId
        var target = await CreateTargetEmployeeAsync(supervisorId: DefaultEmployeeId);
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-3));
        var checkInUtc = date.ToDateTime(new(9, 0), DateTimeKind.Utc);

        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = target.Id,
            Date = date,
            CheckIn = checkInUtc,
            Timezone = "UTC"
        };
        var timesheet = new TimeSheet
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = target.Id,
            Date = date,
            Status = AttendanceStatus.Present,
            HoursWorked = 0m
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(session);
            db.TimeSheets.Add(timesheet);
            await db.SaveChangesAsync();
        });

        var token = await GetConcurrencyTokenAsync<AttendanceSession>(session.Id);

        // Client has NO attendance.manage permission claim and empty scopes, but is a direct supervisor
        var client = CreateIdempotentClient(token);
        client.DefaultRequestHeaders.Remove("X-Test-Permissions");
        client.DefaultRequestHeaders.Remove("X-Test-PermissionScopes");
        client.DefaultRequestHeaders.Add("X-Test-Permissions", "");
        client.DefaultRequestHeaders.Add(
            "X-Test-PermissionScopes",
            JsonSerializer.Serialize(Array.Empty<PermissionScopeClaim>()));

        var req = new ManagerClockOutRequest
        {
            Id = session.Id,
            Reason = "Supervisor closing punch",
            CheckOutTime = new TimeOnly(17, 0),
            CheckOutDate = date
        };

        var (rsp, response) =
            await client.POSTAsync<ManagerClockOutEndpoint, ManagerClockOutRequest, SessionResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.ShouldNotBeNull();
        response.CheckOut.ShouldNotBeNull();
    }

    [Fact]
    public async Task ManagerClockOut_NonSupervisorWithoutManagePermission_ReturnsNotFound()
    {
        // Target employee reports to another employee, NOT DefaultEmployeeId
        var otherSupervisor = await CreateTargetEmployeeAsync();
        var target = await CreateTargetEmployeeAsync(supervisorId: otherSupervisor.Id);
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-3));

        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = target.Id,
            Date = date,
            CheckIn = date.ToDateTime(new(9, 0), DateTimeKind.Utc),
            Timezone = "UTC"
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(session);
            await db.SaveChangesAsync();
        });

        var token = await GetConcurrencyTokenAsync<AttendanceSession>(session.Id);

        // Client has NO permissions and is not a supervisor
        var client = CreateIdempotentClient(token);
        client.DefaultRequestHeaders.Remove("X-Test-Permissions");
        client.DefaultRequestHeaders.Remove("X-Test-PermissionScopes");
        client.DefaultRequestHeaders.Add("X-Test-Permissions", "");
        client.DefaultRequestHeaders.Add(
            "X-Test-PermissionScopes",
            JsonSerializer.Serialize(Array.Empty<PermissionScopeClaim>()));

        var req = new ManagerClockOutRequest
        {
            Id = session.Id,
            Reason = "Unauthorized clock-out attempt",
            CheckOutTime = new TimeOnly(17, 0),
            CheckOutDate = date
        };

        var (rsp, _) =
            await client.POSTAsync<ManagerClockOutEndpoint, ManagerClockOutRequest, SessionResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ManagerClockOut_CrossBranch_ReturnsNotFound()
    {
        var otherBranch = new Branch
        {
            OrganizationId = DefaultOrganizationId,
            Name = "Other Branch",
            Code = "OTHER"
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(otherBranch);
            await db.SaveChangesAsync();
        });

        var target = await CreateTargetEmployeeAsync(otherBranch.Id);
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2));

        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = target.Id,
            BranchId = otherBranch.Id,
            Date = date,
            CheckIn = date.ToDateTime(new(9, 0), DateTimeKind.Utc),
            Timezone = "UTC"
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(session);
            await db.SaveChangesAsync();
        });

        var token = await GetConcurrencyTokenAsync<AttendanceSession>(session.Id);

        // Client has attendance.manage scoped ONLY to DefaultBranchId (not otherBranch)
        var client = CreateIdempotentClient(token);
        client.DefaultRequestHeaders.Remove("X-Test-Permissions");
        client.DefaultRequestHeaders.Remove("X-Test-PermissionScopes");
        client.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.AttendanceManage);
        client.DefaultRequestHeaders.Add(
            "X-Test-PermissionScopes",
            JsonSerializer.Serialize(
                new[]
                {
                    new PermissionScopeClaim(AppPermissions.AttendanceManage, false, [DefaultBranchId])
                }));

        var req = new ManagerClockOutRequest
        {
            Id = session.Id,
            Reason = "Clock out across branch",
            CheckOutTime = new TimeOnly(17, 0),
            CheckOutDate = date
        };

        var (rsp, _) =
            await client.POSTAsync<ManagerClockOutEndpoint, ManagerClockOutRequest, SessionResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ManagerClockOut_OvernightShift_ComputesCorrectMinutesAndDate()
    {
        var target = await CreateTargetEmployeeAsync();
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-5));
        var checkInUtc = date.ToDateTime(new(22, 0), DateTimeKind.Utc);
        var checkOutDate = date.AddDays(1);
        var checkOutUtc = checkOutDate.ToDateTime(new(6, 0), DateTimeKind.Utc);

        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = target.Id,
            Date = date,
            CheckIn = checkInUtc,
            Timezone = "UTC"
        };
        var timesheet = new TimeSheet
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = target.Id,
            Date = date,
            Status = AttendanceStatus.Present,
            HoursWorked = 0m
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(session);
            db.TimeSheets.Add(timesheet);
            await db.SaveChangesAsync();
        });

        var token = await GetConcurrencyTokenAsync<AttendanceSession>(session.Id);
        var client = CreateIdempotentClient(token);

        var req = new ManagerClockOutRequest
        {
            Id = session.Id,
            Reason = "Overnight shift checkout",
            CheckOutTime = new TimeOnly(6, 0),
            CheckOutDate = checkOutDate
        };

        var (rsp, response) =
            await client.POSTAsync<ManagerClockOutEndpoint, ManagerClockOutRequest, SessionResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.ShouldNotBeNull();
        response.CheckOut.ShouldBe(checkOutUtc);
        response.TotalMinutes.ShouldBe(480); // 8 hours
    }

    [Fact]
    public async Task ManagerClockOut_OverlapWithLaterSession_ReturnsConflict()
    {
        var target = await CreateTargetEmployeeAsync();
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-4));

        var openSession = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = target.Id,
            Date = date,
            CheckIn = date.ToDateTime(new(8, 0), DateTimeKind.Utc),
            CheckOut = date.ToDateTime(new(12, 0), DateTimeKind.Utc),
            TotalMinutes = 240,
            Timezone = "UTC"
        };
        var laterSession = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = target.Id,
            Date = date,
            CheckIn = date.ToDateTime(new(14, 0), DateTimeKind.Utc),
            CheckOut = date.ToDateTime(new(18, 0), DateTimeKind.Utc),
            TotalMinutes = 240,
            Timezone = "UTC"
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.AddRange(openSession, laterSession);
            await db.SaveChangesAsync();

            // Reopen openSession directly via ExecuteUpdate to simulate an open punch prior to a later closed punch
            await db.AttendanceSessions.Where(s => s.Id == openSession.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.CheckOut, (DateTime?)null));
        });

        var token = await GetConcurrencyTokenAsync<AttendanceSession>(openSession.Id);
        var client = CreateIdempotentClient(token);

        // Attempt to clock out openSession at 15:00, which overlaps laterSession (14:00 - 18:00)
        var req = new ManagerClockOutRequest
        {
            Id = openSession.Id,
            Reason = "Overlapping checkout",
            CheckOutTime = new TimeOnly(15, 0),
            CheckOutDate = date
        };

        var (rsp, _) =
            await client.POSTAsync<ManagerClockOutEndpoint, ManagerClockOutRequest, SessionResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task ManagerClockOut_CheckOutBeforeCheckIn_ReturnsBadRequest()
    {
        var target = await CreateTargetEmployeeAsync();
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2));

        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = target.Id,
            Date = date,
            CheckIn = date.ToDateTime(new(10, 0), DateTimeKind.Utc),
            Timezone = "UTC"
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(session);
            await db.SaveChangesAsync();
        });

        var token = await GetConcurrencyTokenAsync<AttendanceSession>(session.Id);
        var client = CreateIdempotentClient(token);

        var req = new ManagerClockOutRequest
        {
            Id = session.Id,
            Reason = "Checkout earlier than checkin",
            CheckOutTime = new TimeOnly(9, 0),
            CheckOutDate = date
        };

        var (rsp, _) =
            await client.POSTAsync<ManagerClockOutEndpoint, ManagerClockOutRequest, SessionResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ManagerClockOut_EmptyReason_ReturnsBadRequest()
    {
        var target = await CreateTargetEmployeeAsync();
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2));

        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = target.Id,
            Date = date,
            CheckIn = date.ToDateTime(new(10, 0), DateTimeKind.Utc),
            Timezone = "UTC"
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(session);
            await db.SaveChangesAsync();
        });

        var token = await GetConcurrencyTokenAsync<AttendanceSession>(session.Id);
        var client = CreateIdempotentClient(token);

        var req = new ManagerClockOutRequest
        {
            Id = session.Id,
            Reason = "" // empty reason violates validation rule
        };

        var (rsp, _) =
            await client.POSTAsync<ManagerClockOutEndpoint, ManagerClockOutRequest, SessionResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ManagerClockOut_ClockOutNowWhenCheckInInFuture_ReturnsBadRequest()
    {
        var target = await CreateTargetEmployeeAsync();
        var date = DateOnly.FromDateTime(DateTime.UtcNow);
        var futureCheckIn = DateTime.UtcNow.AddHours(2); // In the future

        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = target.Id,
            Date = date,
            CheckIn = futureCheckIn,
            Timezone = "UTC"
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(session);
            await db.SaveChangesAsync();
        });

        var token = await GetConcurrencyTokenAsync<AttendanceSession>(session.Id);
        var client = CreateIdempotentClient(token);

        var req = new ManagerClockOutRequest
        {
            Id = session.Id,
            Reason = "Immediate clock-out when check-in is future"
        };

        var (rsp, _) =
            await client.POSTAsync<ManagerClockOutEndpoint, ManagerClockOutRequest, SessionResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ManagerClockOut_SelfClockOutAttempt_ReturnsForbidden_AndLeavesNoPollution()
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId, // Attempting to clock out own session
            Date = date,
            CheckIn = DateTime.UtcNow.AddHours(-2),
            Timezone = "UTC"
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(session);
            await db.SaveChangesAsync();
        });

        try
        {
            var token = await GetConcurrencyTokenAsync<AttendanceSession>(session.Id);
            var client = CreateIdempotentClient(token);

            var req = new ManagerClockOutRequest
            {
                Id = session.Id,
                Reason = "Trying to bypass GPS"
            };

            var (rsp, _) =
                await client.POSTAsync<ManagerClockOutEndpoint, ManagerClockOutRequest, SessionResponse>(req);

            rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
        finally
        {
            // Clean up to prevent test pollution on DefaultEmployeeId in the shared fixture
            await ExecuteDbContextAsync(async db =>
                await db.AttendanceSessions.Where(s => s.Id == session.Id).ExecuteDeleteAsync());
        }
    }

    [Fact]
    public async Task ManagerClockOut_AlreadyClockedOut_ReturnsConflict()
    {
        var target = await CreateTargetEmployeeAsync();
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2));
        var checkInUtc = date.ToDateTime(new(9, 0), DateTimeKind.Utc);
        var checkOutUtc = date.ToDateTime(new(17, 0), DateTimeKind.Utc);

        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = target.Id,
            Date = date,
            CheckIn = checkInUtc,
            CheckOut = checkOutUtc,
            TotalMinutes = 480,
            Timezone = "UTC"
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(session);
            await db.SaveChangesAsync();
        });

        var token = await GetConcurrencyTokenAsync<AttendanceSession>(session.Id);
        var client = CreateIdempotentClient(token);

        var req = new ManagerClockOutRequest
        {
            Id = session.Id,
            Reason = "Already closed"
        };

        var (rsp, _) =
            await client.POSTAsync<ManagerClockOutEndpoint, ManagerClockOutRequest, SessionResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task ManagerClockOut_ConcurrencyMismatch_ReturnsPreconditionFailed()
    {
        var target = await CreateTargetEmployeeAsync();
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2));
        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = target.Id,
            Date = date,
            CheckIn = DateTime.UtcNow.AddHours(-1),
            Timezone = "UTC"
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(session);
            await db.SaveChangesAsync();
        });

        var staleToken = ConcurrencyTokenHelper.ToHeader(999999);
        var client = CreateIdempotentClient(staleToken);

        var req = new ManagerClockOutRequest
        {
            Id = session.Id,
            Reason = "Stale update"
        };

        var (rsp, _) =
            await client.POSTAsync<ManagerClockOutEndpoint, ManagerClockOutRequest, SessionResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task ManagerClockOut_BackdatedFiltersRedisPings_DiscardsOffTheClockPings()
    {
        var target = await CreateTargetEmployeeAsync();
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-6));
        var checkInUtc = date.ToDateTime(new(9, 0), DateTimeKind.Utc);

        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = target.Id,
            Date = date,
            CheckIn = checkInUtc,
            Timezone = "UTC"
        };
        var timesheet = new TimeSheet
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = target.Id,
            Date = date,
            Status = AttendanceStatus.Present,
            HoursWorked = 0m
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(session);
            db.TimeSheets.Add(timesheet);
            await db.SaveChangesAsync();
        });

        // 3 pings: 10:00 (valid), 15:00 (valid), 18:00 (after 17:00 backdated checkout)
        var ping1 = new RoutePingRecord
            { Lat = 12.90, Lng = 77.50, RecordedAt = date.ToDateTime(new(10, 0), DateTimeKind.Utc) };
        var ping2 = new RoutePingRecord
            { Lat = 12.91, Lng = 77.51, RecordedAt = date.ToDateTime(new(15, 0), DateTimeKind.Utc) };
        var ping3 = new RoutePingRecord
            { Lat = 12.92, Lng = 77.52, RecordedAt = date.ToDateTime(new(18, 0), DateTimeKind.Utc) };

        RedisDbMock.Setup(db => db.KeyExistsAsync($"seyal:route:{session.Id}", CommandFlags.None)).ReturnsAsync(true);
        RedisDbMock.Setup(db => db.KeyRenameAsync(
            $"seyal:route:{session.Id}",
            $"seyal:route:{session.Id}:processing",
            When.Always,
            CommandFlags.None)).ReturnsAsync(true);
        RedisDbMock.Setup(db => db.ListRangeAsync($"seyal:route:{session.Id}:processing", 0, -1, CommandFlags.None))
                   .ReturnsAsync(
                   [
                       JsonSerializer.Serialize(ping1), JsonSerializer.Serialize(ping2), JsonSerializer.Serialize(ping3)
                   ]);
        RedisDbMock.Setup(db => db.KeyDeleteAsync($"seyal:route:{session.Id}:processing", CommandFlags.None))
                   .ReturnsAsync(true);
        RedisDbMock.Setup(db => db.SortedSetRemoveAsync(
            "seyal:route_sessions",
            session.Id.ToString(),
            CommandFlags.None)).ReturnsAsync(true);

        var token = await GetConcurrencyTokenAsync<AttendanceSession>(session.Id);
        var client = CreateIdempotentClient(token);

        var req = new ManagerClockOutRequest
        {
            Id = session.Id,
            Reason = "Backdated to 17:00",
            CheckOutTime = new TimeOnly(17, 0),
            CheckOutDate = date
        };

        var (rsp, response) =
            await client.POSTAsync<ManagerClockOutEndpoint, ManagerClockOutRequest, SessionResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var closed = await FindEntityAsync<AttendanceSession>(session.Id);
        closed.ShouldNotBeNull();
        closed.RoutePings.Count.ShouldBe(2);
        closed.RoutePings.ShouldContain(p => p.RecordedAt == ping1.RecordedAt);
        closed.RoutePings.ShouldContain(p => p.RecordedAt == ping2.RecordedAt);
        closed.RoutePings.ShouldNotContain(p => p.RecordedAt == ping3.RecordedAt);
    }

    [Fact]
    public async Task ManagerClockOut_FutureCheckoutTime_ReturnsBadRequest()
    {
        var target = await CreateTargetEmployeeAsync();
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5));
        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = target.Id,
            Date = date,
            CheckIn = date.ToDateTime(new(9, 0), DateTimeKind.Utc),
            Timezone = "UTC"
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(session);
            await db.SaveChangesAsync();
        });

        var token = await GetConcurrencyTokenAsync<AttendanceSession>(session.Id);
        var client = CreateIdempotentClient(token);

        var req = new ManagerClockOutRequest
        {
            Id = session.Id,
            Reason = "Future checkout time",
            CheckOutTime = new TimeOnly(18, 0),
            CheckOutDate = date
        };

        var (rsp, _) =
            await client.POSTAsync<ManagerClockOutEndpoint, ManagerClockOutRequest, SessionResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ManagerClockOut_OverlongSessionWithoutExplicitTime_ReturnsBadRequest()
    {
        var target = await CreateTargetEmployeeAsync();
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2));
        var checkInUtc = DateTime.UtcNow.AddHours(-30); // 30 hours open (> 1440 min)

        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = target.Id,
            Date = date,
            CheckIn = checkInUtc,
            Timezone = "UTC"
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(session);
            await db.SaveChangesAsync();
        });

        var token = await GetConcurrencyTokenAsync<AttendanceSession>(session.Id);
        var client = CreateIdempotentClient(token);

        var req = new ManagerClockOutRequest
        {
            Id = session.Id,
            Reason = "Forgot to clock out 30h ago"
        };

        var (rsp, _) =
            await client.POSTAsync<ManagerClockOutEndpoint, ManagerClockOutRequest, SessionResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}