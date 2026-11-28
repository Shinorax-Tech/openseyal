using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Timesheets;
using Seyal.Features.Attendance.Wfh;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Timesheets;

public class BackfillAttendanceTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private static DateOnly Wednesday => new(2026, 11, 4); // Normal working day
    private static DateOnly Thursday => new(2026, 11, 5);  // Normal working day
    private static DateOnly Friday => new(2026, 11, 6);    // Normal working day
    private static DateOnly Saturday => new(2026, 11, 7);  // Rest day (Weekend)

    // ==========================================
    // 1. Validation Tests (400 Bad Request)
    // ==========================================

    [Fact]
    public async Task BackfillAttendance_EmptyEmployeeId_ReturnsBadRequest()
    {
        var req = new BackfillAttendanceRequest
        {
            EmployeeId = Guid.Empty,
            Days = [new() { Date = Wednesday, Status = BackfillAttendanceStatus.Present }]
        };

        var (rsp, _) = await CreateIdempotentClient()
                           .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                               BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task BackfillAttendance_EmptyDays_ReturnsBadRequest()
    {
        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            Days = []
        };

        var (rsp, _) = await CreateIdempotentClient()
                           .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                               BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task BackfillAttendance_DuplicateDates_ReturnsBadRequest()
    {
        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            Days =
            [
                new() { Date = Wednesday, Status = BackfillAttendanceStatus.Present },
                new() { Date = Wednesday, Status = BackfillAttendanceStatus.Absent }
            ]
        };

        var (rsp, _) = await CreateIdempotentClient()
                           .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                               BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task BackfillAttendance_LeaveWithoutLeaveType_ReturnsBadRequest()
    {
        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            Days = [new() { Date = Wednesday, Status = BackfillAttendanceStatus.Leave, LeaveType = null }]
        };

        var (rsp, _) = await CreateIdempotentClient()
                           .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                               BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task BackfillAttendance_NonLeaveWithLeaveType_ReturnsBadRequest()
    {
        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            Days = [new() { Date = Wednesday, Status = BackfillAttendanceStatus.Present, LeaveType = LeaveType.Sick }]
        };

        var (rsp, _) = await CreateIdempotentClient()
                           .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                               BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory, InlineData(BackfillAttendanceStatus.Absent), InlineData(BackfillAttendanceStatus.Holiday),
     InlineData(BackfillAttendanceStatus.RestDay)]
    public async Task BackfillAttendance_IsHalfDayOnInvalidStatus_ReturnsBadRequest(BackfillAttendanceStatus status)
    {
        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            Days = [new() { Date = Wednesday, Status = status, IsHalfDay = true }]
        };

        var (rsp, _) = await CreateIdempotentClient()
                           .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                               BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    // ==========================================
    // 2. Authentication & Authorization Tests
    // ==========================================

    [Fact]
    public async Task BackfillAttendance_WithoutAttendanceManagePermission_ReturnsForbidden()
    {
        var client = CreateIdempotentClient();
        client.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");

        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            Days = [new() { Date = Wednesday, Status = BackfillAttendanceStatus.Present }]
        };

        var (rsp, _) = await client
                           .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                               BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task BackfillAttendance_LeaveWithoutLeavePermission_FailsItemWith403()
    {
        var client = CreateIdempotentClient();
        client.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.AttendanceManage);

        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            Days = [new() { Date = Wednesday, Status = BackfillAttendanceStatus.Leave, LeaveType = LeaveType.Casual }]
        };

        var (rsp, res) = await client
                             .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                                 BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Failed.Count.ShouldBe(1);
        res.Failed[0].Status.ShouldBe(403);
        res.Failed[0].Errors["Scope"].ShouldContain(e => e.Contains("Leave management or approval permission"));
    }

    // ==========================================
    // 3. Employee & Employment Period Tests
    // ==========================================

    [Fact]
    public async Task BackfillAttendance_EmployeeNotFound_ReturnsNotFound()
    {
        var req = new BackfillAttendanceRequest
        {
            EmployeeId = Guid.NewGuid(),
            Days = [new() { Date = Wednesday, Status = BackfillAttendanceStatus.Present }]
        };

        var (rsp, _) = await CreateIdempotentClient()
                           .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                               BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task BackfillAttendance_DateBeforeJoinedAt_FailsItemWith409()
    {
        var earlyDate = new DateOnly(1990, 1, 1);
        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            Days = [new() { Date = earlyDate, Status = BackfillAttendanceStatus.Present }]
        };

        var (rsp, res) = await CreateIdempotentClient()
                             .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                                 BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Failed.Count.ShouldBe(1);
        res.Failed[0].Status.ShouldBe(409);
        res.Failed[0].Errors["Date"].ShouldContain(e => e.Contains("outside the employee's employment period"));
    }

    [Fact]
    public async Task BackfillAttendance_DateAfterExitDate_FailsItemWith409()
    {
        var exitDate = Wednesday.AddDays(-1);
        var testEmployeeId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                Id = Guid.NewGuid(),
                Email = $"exit_{Guid.NewGuid():N}@test.com",
                ClerkId = Guid.NewGuid().ToString(),
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);
            db.Employees.Add(
                new()
                {
                    Id = testEmployeeId,
                    OrganizationId = DefaultOrganizationId,
                    UserId = user.Id,
                    JoinedAt = exitDate.AddYears(-1),
                    ExitDate = exitDate,
                    Status = EmployeeStatus.Separated,
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId,
                            EffectiveFrom = exitDate.AddYears(-1),
                            EffectiveTo = exitDate,
                            BranchId = DefaultBranchId
                        }
                    ]
                });
            await db.SaveChangesAsync();
        });

        var req = new BackfillAttendanceRequest
        {
            EmployeeId = testEmployeeId,
            Days = [new() { Date = Wednesday, Status = BackfillAttendanceStatus.Present }]
        };

        var (rsp, res) = await CreateIdempotentClient()
                             .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                                 BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Failed.Count.ShouldBe(1);
        res.Failed[0].Status.ShouldBe(409);
        res.Failed[0].Errors["Date"].ShouldContain(e => e.Contains("outside the employee's employment period"));
    }

    // ==========================================
    // 4. Successful Attendance Status Backfilling
    // ==========================================

    [Fact]
    public async Task BackfillAttendance_Present_CreatesSessionAndTimesheet()
    {
        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            Days = [new() { Date = Wednesday, Status = BackfillAttendanceStatus.Present }]
        };

        var (rsp, res) = await CreateIdempotentClient()
                             .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                                 BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Successful.Count.ShouldBe(1);
        var success = res.Successful[0];
        success.Status.ShouldBe(201);
        success.TimeSheetId.ShouldNotBeNull();
        success.SessionId.ShouldNotBeNull();
        success.ConcurrencyToken.ShouldNotBeNull();

        var timesheet = await FindEntityAsync<TimeSheet>(success.TimeSheetId!.Value);
        timesheet!.Status.ShouldBe(AttendanceStatus.Present);
        timesheet.HoursWorked.ShouldBe(8m);
        timesheet.HoursObserved.ShouldBe(8m);

        var session = await FindEntityAsync<AttendanceSession>(success.SessionId!.Value);
        session!.TotalMinutes.ShouldBe(480);
    }

    [Fact]
    public async Task BackfillAttendance_PresentHalfDay_CreatesHalfDaySessionAndTimesheet()
    {
        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            Days = [new() { Date = Thursday, Status = BackfillAttendanceStatus.Present, IsHalfDay = true }]
        };

        var (rsp, res) = await CreateIdempotentClient()
                             .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                                 BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Successful.Count.ShouldBe(1);
        var success = res.Successful[0];
        success.Status.ShouldBe(201);

        var timesheet = await FindEntityAsync<TimeSheet>(success.TimeSheetId!.Value);
        timesheet!.Status.ShouldBe(AttendanceStatus.Present);
        timesheet.HoursWorked.ShouldBe(4m);
        timesheet.HoursObserved.ShouldBe(4m);

        var session = await FindEntityAsync<AttendanceSession>(success.SessionId!.Value);
        session!.TotalMinutes.ShouldBe(240);
    }

    [Fact]
    public async Task BackfillAttendance_Late_SetsLateStatusAndAdjustedStart()
    {
        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            Days = [new() { Date = Friday, Status = BackfillAttendanceStatus.Late }]
        };

        var (rsp, res) = await CreateIdempotentClient()
                             .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                                 BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Successful.Count.ShouldBe(1);
        var success = res.Successful[0];
        success.Status.ShouldBe(201);

        var timesheet = await FindEntityAsync<TimeSheet>(success.TimeSheetId!.Value);
        timesheet!.Status.ShouldBe(AttendanceStatus.Late);

        var session = await FindEntityAsync<AttendanceSession>(success.SessionId!.Value);
        session!.CheckIn.TimeOfDay.Minutes.ShouldBe(1); // 09:01 AM (after grace)
    }

    [Fact]
    public async Task BackfillAttendance_WorkFromHome_SetsWfhStatusAndSession()
    {
        var targetDate = new DateOnly(2026, 11, 2); // Monday
        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            Days = [new() { Date = targetDate, Status = BackfillAttendanceStatus.WorkFromHome }]
        };

        var (rsp, res) = await CreateIdempotentClient()
                             .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                                 BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Successful.Count.ShouldBe(1);
        var success = res.Successful[0];
        success.Status.ShouldBe(201);

        var timesheet = await FindEntityAsync<TimeSheet>(success.TimeSheetId!.Value);
        timesheet!.Status.ShouldBe(AttendanceStatus.WorkFromHome);
        timesheet.HoursWorked.ShouldBe(8m);
    }

    [Theory, InlineData(BackfillAttendanceStatus.Absent, AttendanceStatus.Absent),
     InlineData(BackfillAttendanceStatus.Holiday, AttendanceStatus.Holiday),
     InlineData(BackfillAttendanceStatus.RestDay, AttendanceStatus.RestDay)]
    public async Task BackfillAttendance_NonWorkedStatuses_CreatesTimesheetWithoutSession(
        BackfillAttendanceStatus backfillStatus,
        AttendanceStatus expectedStatus)
    {
        var targetDate = backfillStatus == BackfillAttendanceStatus.Absent
                             ? new(2026, 11, 3)
                             : backfillStatus == BackfillAttendanceStatus.Holiday
                                 ? new(2026, 11, 10)
                                 : Saturday;

        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            Days = [new() { Date = targetDate, Status = backfillStatus }]
        };

        var (rsp, res) = await CreateIdempotentClient()
                             .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                                 BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Successful.Count.ShouldBe(1);
        var success = res.Successful[0];
        success.Status.ShouldBe(201);
        success.SessionId.ShouldBeNull();

        var timesheet = await FindEntityAsync<TimeSheet>(success.TimeSheetId!.Value);
        timesheet!.Status.ShouldBe(expectedStatus);
        timesheet.HoursWorked.ShouldBe(0m);
        timesheet.HoursObserved.ShouldBe(0m);
    }

    [Fact]
    public async Task BackfillAttendance_LeaveOnWorkingDay_CreatesApprovedLeaveRequestAndAllocations()
    {
        var targetDate = new DateOnly(2026, 11, 12); // Thursday
        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            Days =
            [
                new()
                {
                    Date = targetDate,
                    Status = BackfillAttendanceStatus.Leave,
                    LeaveType = LeaveType.Sick,
                    Reason = "Medical appointment"
                }
            ]
        };

        var (rsp, res) = await CreateIdempotentClient()
                             .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                                 BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Successful.Count.ShouldBe(1);
        var success = res.Successful[0];
        success.Status.ShouldBe(201);
        success.TimeSheetId.ShouldBeNull(); // No timesheet created for Leave
        success.LeaveRequestId.ShouldNotBeNull();

        var leave = await FindEntityAsync<LeaveRequest>(success.LeaveRequestId!.Value);
        leave!.Status.ShouldBe(RequestStatus.Approved);
        leave.Type.ShouldBe(LeaveType.Sick);
        leave.TotalDays.ShouldBe(1m);
        leave.Reason.ShouldBe("Medical appointment");

        var allocations = await ExecuteDbContextAsync(async db =>
                              await db.RequestDayAllocations
                                      .Where(a => a.LeaveRequestId == leave.Id)
                                      .ToListAsync());
        allocations.Count.ShouldBe(1);
        allocations[0].Days.ShouldBe(1m);
    }

    [Fact]
    public async Task BackfillAttendance_LeaveOnNonWorkingDay_FailsItemWith400()
    {
        // Saturday is non-working day in Default WorkWeekProfile
        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            Days =
            [
                new()
                {
                    Date = Saturday,
                    Status = BackfillAttendanceStatus.Leave,
                    LeaveType = LeaveType.Casual
                }
            ]
        };

        var (rsp, res) = await CreateIdempotentClient()
                             .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                                 BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Failed.Count.ShouldBe(1);
        res.Failed[0].Status.ShouldBe(400);
        res.Failed[0].Errors["Date"].ShouldContain(e => e.Contains("no chargeable working days"));
    }

    // ==========================================
    // 5. Conflict Behavior = Skip
    // ==========================================

    [Fact]
    public async Task BackfillAttendance_ExistingTimesheet_WithSkip_SkipsDay()
    {
        var existingDate = new DateOnly(2026, 11, 16); // Monday
        await ExecuteDbContextAsync(async db =>
        {
            db.TimeSheets.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    Date = existingDate,
                    Status = AttendanceStatus.Absent
                });
            await db.SaveChangesAsync();
        });

        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            OnConflict = BackfillConflictBehavior.Skip,
            Days = [new() { Date = existingDate, Status = BackfillAttendanceStatus.Present }]
        };

        var (rsp, res) = await CreateIdempotentClient()
                             .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                                 BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Skipped.Count.ShouldBe(1);
        res.Skipped[0].Date.ShouldBe(existingDate);
        res.Skipped[0].Reason.ShouldContain("Existing attendance, leave, or WFH record found.");

        var existingSheet = await ExecuteDbContextAsync(async db =>
                                await db.TimeSheets.FirstAsync(t
                                    => t.EmployeeId == DefaultEmployeeId && t.Date == existingDate));
        existingSheet.Status.ShouldBe(AttendanceStatus.Absent); // Untouched
    }

    // ==========================================
    // 6. Conflict Behavior = Override
    // ==========================================

    [Fact]
    public async Task BackfillAttendance_ExistingTimesheet_WithOverride_UpdatesStatusAndHours()
    {
        var existingDate = new DateOnly(2026, 11, 17); // Tuesday
        var sheetId = Guid.Empty;
        await ExecuteDbContextAsync(async db =>
        {
            var sheet = new TimeSheet
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                Date = existingDate,
                Status = AttendanceStatus.Absent,
                HoursWorked = 0m
            };
            db.TimeSheets.Add(sheet);
            await db.SaveChangesAsync();
            sheetId = sheet.Id;
        });

        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            OnConflict = BackfillConflictBehavior.Override,
            Days = [new() { Date = existingDate, Status = BackfillAttendanceStatus.Present }]
        };

        var (rsp, res) = await CreateIdempotentClient()
                             .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                                 BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Successful.Count.ShouldBe(1);
        res.Successful[0].Status.ShouldBe(200); // 200 for update vs 201 for create
        res.Successful[0].TimeSheetId.ShouldBe(sheetId);

        var updatedSheet = await FindEntityAsync<TimeSheet>(sheetId);
        updatedSheet!.Status.ShouldBe(AttendanceStatus.Present);
        updatedSheet.HoursWorked.ShouldBe(8m);
        updatedSheet.HoursObserved.ShouldBe(8m);
    }

    [Fact]
    public async Task BackfillAttendance_ExistingSessions_WithOverride_ReplacesSession()
    {
        var existingDate = new DateOnly(2026, 11, 18); // Wednesday
        var oldSessionId = Guid.Empty;
        await ExecuteDbContextAsync(async db =>
        {
            var oldSession = new AttendanceSession
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                Date = existingDate,
                CheckIn = existingDate.ToDateTime(new(10, 0), DateTimeKind.Utc),
                CheckOut = existingDate.ToDateTime(new(12, 0), DateTimeKind.Utc),
                TotalMinutes = 120,
                Timezone = "UTC"
            };
            db.AttendanceSessions.Add(oldSession);
            await db.SaveChangesAsync();
            oldSessionId = oldSession.Id;
        });

        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            OnConflict = BackfillConflictBehavior.Override,
            Days = [new() { Date = existingDate, Status = BackfillAttendanceStatus.Present }]
        };

        var (rsp, res) = await CreateIdempotentClient()
                             .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                                 BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Successful.Count.ShouldBe(1);
        var newSessionId = res.Successful[0].SessionId;
        newSessionId.ShouldNotBeNull();
        newSessionId.Value.ShouldNotBe(oldSessionId);

        var oldSession = await ExecuteDbContextAsync(async db =>
                             await db.AttendanceSessions.IgnoreQueryFilters().FirstAsync(s => s.Id == oldSessionId));
        oldSession.DeletedAt.ShouldNotBeNull(); // Soft deleted

        var newSession = await FindEntityAsync<AttendanceSession>(newSessionId.Value);
        newSession!.TotalMinutes.ShouldBe(480);
    }

    [Fact]
    public async Task BackfillAttendance_ExistingSingleDayWfh_WithOverride_CancelsWfhAndRestoresBalance()
    {
        var targetDate = new DateOnly(2026, 11, 19); // Thursday
        var (start, end) = WfhRules.Bounds(WfhAllocationPeriod.Monthly, targetDate);

        var wfhId = Guid.Empty;
        var balanceId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var balance = new WfhBalance
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                Period = WfhAllocationPeriod.Monthly,
                PeriodStart = start,
                PeriodEnd = end,
                AllottedDays = 4,
                UsedDays = 1
            };
            var wfh = new WfhRequest
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                StartDate = targetDate,
                EndDate = targetDate,
                TotalDays = 1,
                Status = RequestStatus.Approved,
                Reason = "Existing WFH"
            };
            wfh.Allocations.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    Days = 1,
                    Balance = balance
                });

            db.WfhRequests.Add(wfh);
            await db.SaveChangesAsync();
            wfhId = wfh.Id;
            balanceId = balance.Id;
        });

        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            OnConflict = BackfillConflictBehavior.Override,
            Days = [new() { Date = targetDate, Status = BackfillAttendanceStatus.Present }]
        };

        var (rsp, res) = await CreateIdempotentClient()
                             .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                                 BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Successful.Count.ShouldBe(1);

        var cancelledWfh = await FindEntityAsync<WfhRequest>(wfhId);
        cancelledWfh!.Status.ShouldBe(RequestStatus.Cancelled);
        cancelledWfh.CancelledAt.ShouldNotBeNull();

        var balanceAfter = await FindEntityAsync<WfhBalance>(balanceId);
        balanceAfter!.UsedDays.ShouldBe(0m); // Restored
    }

    [Fact]
    public async Task BackfillAttendance_ExistingSingleDayLeave_WithOverride_CancelsLeaveAndReversesDebit()
    {
        var targetDate = new DateOnly(2026, 11, 20); // Friday
        var leaveId = Guid.Empty;
        var balanceId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var leave = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                StartDate = targetDate,
                EndDate = targetDate,
                TotalDays = 1,
                Type = LeaveType.Casual,
                Status = RequestStatus.Approved,
                Reason = "Old leave"
            };
            var balance = new LeaveBalance
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                LeaveType = LeaveType.Casual,
                Balance = 4m
            };
            var debit = new LeaveTransaction
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                LeaveType = LeaveType.Casual,
                Type = LeaveTransactionType.Debit,
                Change = -1m,
                ReferenceId = leave.Id,
                AttributionDate = targetDate,
                Note = "Original debit"
            };

            db.LeaveRequests.Add(leave);
            db.LeaveBalances.Add(balance);
            db.LeaveTransactions.Add(debit);
            await db.SaveChangesAsync();
            leaveId = leave.Id;
            balanceId = balance.Id;
        });

        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            OnConflict = BackfillConflictBehavior.Override,
            Days = [new() { Date = targetDate, Status = BackfillAttendanceStatus.Present }]
        };

        var (rsp, res) = await CreateIdempotentClient()
                             .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                                 BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Successful.Count.ShouldBe(1);

        var cancelledLeave = await FindEntityAsync<LeaveRequest>(leaveId);
        cancelledLeave!.Status.ShouldBe(RequestStatus.Cancelled);

        var balanceAfter = await FindEntityAsync<LeaveBalance>(balanceId);
        balanceAfter!.Balance.ShouldBe(5m); // 4 + 1 refunded

        var reversal = await ExecuteDbContextAsync(async db =>
                           await db.LeaveTransactions.FirstOrDefaultAsync(t
                               => t.ReferenceId == leaveId && t.Type == LeaveTransactionType.Reversal));
        reversal.ShouldNotBeNull();
        reversal.Change.ShouldBe(1m);
    }

    [Fact]
    public async Task BackfillAttendance_MultiDayLeaveConflict_FailsItemWith409()
    {
        var targetDate = new DateOnly(2026, 11, 23); // Monday
        await ExecuteDbContextAsync(async db =>
        {
            db.LeaveRequests.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    StartDate = targetDate,
                    EndDate = targetDate.AddDays(2), // Multi-day leave
                    TotalDays = 3,
                    Type = LeaveType.Earned,
                    Status = RequestStatus.Approved,
                    Reason = "Vacation"
                });
            await db.SaveChangesAsync();
        });

        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            OnConflict = BackfillConflictBehavior.Override,
            Days = [new() { Date = targetDate, Status = BackfillAttendanceStatus.Present }]
        };

        var (rsp, res) = await CreateIdempotentClient()
                             .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                                 BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Failed.Count.ShouldBe(1);
        res.Failed[0].Status.ShouldBe(409);
        res.Failed[0].Errors["Date"].ShouldContain(e => e.Contains("Cannot override a multi-day leave request"));
    }

    [Fact]
    public async Task BackfillAttendance_MultiDayWfhConflict_FailsItemWith409()
    {
        var targetDate = new DateOnly(2026, 11, 24); // Tuesday
        await ExecuteDbContextAsync(async db =>
        {
            db.WfhRequests.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    StartDate = targetDate,
                    EndDate = targetDate.AddDays(1), // Multi-day WFH
                    TotalDays = 2,
                    Status = RequestStatus.Approved,
                    Reason = "Multi-day remote"
                });
            await db.SaveChangesAsync();
        });

        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            OnConflict = BackfillConflictBehavior.Override,
            Days = [new() { Date = targetDate, Status = BackfillAttendanceStatus.Present }]
        };

        var (rsp, res) = await CreateIdempotentClient()
                             .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                                 BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Failed.Count.ShouldBe(1);
        res.Failed[0].Status.ShouldBe(409);
        res.Failed[0].Errors["Date"].ShouldContain(e => e.Contains("Cannot override a multi-day WFH request"));
    }

    // ==========================================
    // 7. Partial Success & Batch Processing (207)
    // ==========================================

    [Fact]
    public async Task BackfillAttendance_MixedBatch_Returns207MultiStatusWithIsolation()
    {
        var daySuccess = new DateOnly(2026, 11, 25);  // Wednesday
        var dayConflict = new DateOnly(2026, 11, 26); // Thursday (Seed conflict)
        var dayFail = new DateOnly(1985, 1, 1);       // Outside employment

        await ExecuteDbContextAsync(async db =>
        {
            db.TimeSheets.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    Date = dayConflict,
                    Status = AttendanceStatus.Absent
                });
            await db.SaveChangesAsync();
        });

        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            OnConflict = BackfillConflictBehavior.Skip,
            Days =
            [
                new() { Date = daySuccess, Status = BackfillAttendanceStatus.Present },
                new() { Date = dayConflict, Status = BackfillAttendanceStatus.Present },
                new() { Date = dayFail, Status = BackfillAttendanceStatus.Present }
            ]
        };

        var (rsp, res) = await CreateIdempotentClient()
                             .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                                 BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.TotalProcessed.ShouldBe(3);
        res.Successful.Count.ShouldBe(1);
        res.Skipped.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(1);

        res.Successful[0].Index.ShouldBe(0);
        res.Successful[0].Date.ShouldBe(daySuccess);

        res.Skipped[0].Index.ShouldBe(1);
        res.Skipped[0].Date.ShouldBe(dayConflict);

        res.Failed[0].Index.ShouldBe(2);
        res.Failed[0].Date.ShouldBe(dayFail);
        res.Failed[0].Status.ShouldBe(409);

        // Verify successful day was saved despite failure of day 2
        var successSheet = await ExecuteDbContextAsync(async db =>
                               await db.TimeSheets.FirstOrDefaultAsync(t
                                   => t.EmployeeId == DefaultEmployeeId && t.Date == daySuccess));
        successSheet.ShouldNotBeNull();
        successSheet.Status.ShouldBe(AttendanceStatus.Present);
    }

    [Fact]
    public async Task BackfillAttendance_OutOfOrderDates_PreservesOriginalIndicesInResponse()
    {
        var d1 = new DateOnly(2026, 11, 30); // Monday
        var d2 = new DateOnly(2026, 11, 27); // Friday (earlier)
        var d3 = new DateOnly(2026, 11, 28); // Saturday (middle)

        var req = new BackfillAttendanceRequest
        {
            EmployeeId = DefaultEmployeeId,
            Days =
            [
                new() { Date = d1, Status = BackfillAttendanceStatus.Present },
                new() { Date = d2, Status = BackfillAttendanceStatus.Present },
                new() { Date = d3, Status = BackfillAttendanceStatus.RestDay }
            ]
        };

        var (rsp, res) = await CreateIdempotentClient()
                             .POSTAsync<BackfillAttendanceEndpoint, BackfillAttendanceRequest,
                                 BackfillAttendanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Successful.Count.ShouldBe(3);

        res.Successful[0].Index.ShouldBe(0);
        res.Successful[0].Date.ShouldBe(d1);

        res.Successful[1].Index.ShouldBe(1);
        res.Successful[1].Date.ShouldBe(d2);

        res.Successful[2].Index.ShouldBe(2);
        res.Successful[2].Date.ShouldBe(d3);
    }
}