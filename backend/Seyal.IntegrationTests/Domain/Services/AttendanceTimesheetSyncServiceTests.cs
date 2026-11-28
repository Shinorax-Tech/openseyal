using Microsoft.EntityFrameworkCore;
using Seyal.Data;
using Seyal.Domain.Common;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services;

public class AttendanceTimesheetSyncServiceTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private static readonly DateOnly WorkDate = new(2026, 10, 19);

    public static TheoryData<bool, decimal> OverlappingProposalHours
        => new()
        {
            { false, 2.02m },
            { true, 24m }
        };

    private static AttendanceTimesheetSyncService Service(AppDbContext db)
        => new(db, new EmployeeAssignmentService(db, db.Clock), new TimesheetEvaluationService());

    private AttendanceSession Session(int start, int? end, DateOnly? date = null)
        => new()
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = date ?? WorkDate,
            CheckIn = WorkDate.ToDateTime(new(start, 0), DateTimeKind.Utc),
            CheckOut = end.HasValue ? WorkDate.ToDateTime(new(end.Value, 0), DateTimeKind.Utc) : null,
            Timezone = "UTC"
        };

    [Fact]
    public async Task Recalculate_UnsavedAddUpdateDeleteRestore_UsesFinalActiveSessions()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var first = Session(8, 9);
            var removed = Session(10, 11);
            var restored = Session(12, 13);
            db.AttendanceSessions.AddRange(first, removed, restored);
            await db.SaveChangesAsync();
            restored.DeletedAt = db.Clock.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync();
            first.CheckOut = first.CheckIn.AddMinutes(90);
            db.AttendanceSessions.Remove(removed);
            restored.DeletedAt = null;
            db.AttendanceSessions.Add(Session(14, 15));

            var sync = Service(db);
            var sheet = await sync.RecalculateDailyTimesheetAsync(DefaultOrganizationId, DefaultEmployeeId, WorkDate);
            sheet.HoursWorked.ShouldBe(3.5m);
            sheet.Status.ShouldBe(AttendanceStatus.Present);
            (await sync.RecalculateDailyTimesheetAsync(DefaultOrganizationId, DefaultEmployeeId, WorkDate))
                .ShouldBeSameAs(sheet);
            db.TimeSheets.Local.Count.ShouldBe(1);
            (await db.TimeSheets.AsNoTracking().CountAsync()).ShouldBe(0); // The service never saves.
            await db.SaveChangesAsync();
        });
        await ExecuteDbContextAsync(async db =>
        {
            var sheet = await db.TimeSheets.AsNoTracking().SingleAsync();
            sheet.HoursWorked.ShouldBe(3.5m);
            (await db.AttendanceSessions.CountAsync()).ShouldBe(3);
        });
    }

    [Fact]
    public async Task Recalculate_DeletedSheet_RestoresIdentityAndPreservesObservedHours()
    {
        Guid id = default;
        await ExecuteDbContextAsync(async db =>
        {
            var sheet = new TimeSheet
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = WorkDate,
                HoursObserved = 6.25m, HoursWorked = 9
            };
            db.TimeSheets.Add(sheet);
            await db.SaveChangesAsync();
            id = sheet.Id;
            db.TimeSheets.Remove(sheet);
            await db.SaveChangesAsync();
        });
        await ExecuteDbContextAsync(async db =>
        {
            var sheet = await Service(db).RecalculateDailyTimesheetAsync(
                            DefaultOrganizationId,
                            DefaultEmployeeId,
                            WorkDate);
            sheet.Id.ShouldBe(id);
            sheet.DeletedAt.ShouldBeNull();
            sheet.HoursObserved.ShouldBe(6.25m);
            sheet.HoursWorked.ShouldBe(0);
            sheet.Status.ShouldBe(AttendanceStatus.Absent);
            await db.SaveChangesAsync();
        });
    }

    [Fact]
    public async Task Recalculate_TrackedWfhApprovalAndCancellation_UsesUnsavedStatus()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(Session(8, null));
            var request = new WfhRequest
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                StartDate = WorkDate, EndDate = WorkDate, Status = RequestStatus.Pending
            };
            db.WfhRequests.Add(request);
            var sync = Service(db);
            var sheet = await sync.RecalculateDailyTimesheetAsync(DefaultOrganizationId, DefaultEmployeeId, WorkDate);
            sheet.Status.ShouldBe(AttendanceStatus.Present);
            request.Status = RequestStatus.Approved;
            (await sync.RecalculateDailyTimesheetAsync(DefaultOrganizationId, DefaultEmployeeId, WorkDate))
                .Status.ShouldBe(AttendanceStatus.WorkFromHome);
            sheet.HoursWorked.ShouldBe(0);
            request.Status = RequestStatus.Cancelled;
            (await sync.RecalculateDailyTimesheetAsync(DefaultOrganizationId, DefaultEmployeeId, WorkDate))
                .Status.ShouldBe(AttendanceStatus.Present);

            // Nothing is saved: these proposals are intentionally incomplete workflow data.
            db.ChangeTracker.Clear();
        });
    }

    [Fact]
    public async Task Recalculate_PersistedWfhCancellation_DoesNotReuseDatabaseApproval()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(Session(8, 9));
            db.WfhRequests.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    StartDate = WorkDate, EndDate = WorkDate, Status = RequestStatus.Approved
                });
            await db.SaveChangesAsync();
            var request = await db.WfhRequests.SingleAsync();
            request.Status = RequestStatus.Cancelled;
            var sheet = await Service(db).RecalculateDailyTimesheetAsync(
                            DefaultOrganizationId,
                            DefaultEmployeeId,
                            WorkDate);
            sheet.Status.ShouldBe(AttendanceStatus.Present);
            db.ChangeTracker.Clear();
        });
    }

    [Fact]
    public async Task Recalculate_DifferentOrganization_IsRejectedWithoutTrackingSheet()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var error = await Should.ThrowAsync<ApiException>(() => Service(db)
                            .RecalculateDailyTimesheetAsync(Guid.NewGuid(), DefaultEmployeeId, WorkDate));
            error.StatusCode.ShouldBe(409);
            db.TimeSheets.Local.ShouldBeEmpty();
        });
    }

    [Fact]
    public async Task Recalculate_MissingDatedAssignment_IsConflict()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var error = await Should.ThrowAsync<ApiException>(() => Service(db)
                            .RecalculateDailyTimesheetAsync(DefaultOrganizationId, DefaultEmployeeId, new(1900, 1, 1)));
            error.StatusCode.ShouldBe(409);
            db.TimeSheets.Local.ShouldBeEmpty();
        });
    }

    [Theory, InlineData("UTC", AttendanceStatus.Late), InlineData("America/New_York", AttendanceStatus.Present)]
    public async Task Recalculate_Lateness_UsesEarliestSessionTimezone(string timezone, AttendanceStatus expected)
    {
        await ExecuteDbContextAsync(async db =>
        {
            var shift = new Shift
            {
                OrganizationId = DefaultOrganizationId, Name = "Morning", StartTime = new(9, 0), EndTime = new(17, 0)
            };
            db.Shifts.Add(shift);
            var assignment = await db.EmployeeAssignments.SingleAsync(a => a.EmployeeId == DefaultEmployeeId);
            assignment.ShiftId = shift.Id;
            await db.SaveChangesAsync();
            var session = Session(12, 13);
            session.Timezone = timezone;
            db.AttendanceSessions.Add(session);
            var sheet = await Service(db).RecalculateDailyTimesheetAsync(
                            DefaultOrganizationId,
                            DefaultEmployeeId,
                            WorkDate);
            sheet.Status.ShouldBe(expected);
            db.ChangeTracker.Clear();
        });
    }

    [Theory, MemberData(nameof(OverlappingProposalHours))]
    public async Task Recalculate_OverlappingProposals_UsesRoundedUnionAndDailyCap(bool exceedsDay, decimal hours)
    {
        await ExecuteDbContextAsync(async db =>
        {
            var first = Session(8, 10);
            first.CheckOut = first.CheckOut!.Value.AddMinutes(1);
            var overlapping = Session(9, 10);
            if (exceedsDay)
                first.CheckOut = first.CheckIn.AddHours(30);
            db.AttendanceSessions.AddRange(first, overlapping);
            var sheet = await Service(db).RecalculateDailyTimesheetAsync(
                            DefaultOrganizationId,
                            DefaultEmployeeId,
                            WorkDate);
            sheet.HoursWorked.ShouldBe(hours);

            // The calculator tolerates legacy overlaps; persistence correctly rejects new overlapping proposals.
            db.ChangeTracker.Clear();
        });
    }

    [Fact]
    public async Task Recalculate_BranchProfileAndAssignmentOverride_UsesDatedProfile()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var branchProfile = new WorkWeekProfile
                { OrganizationId = DefaultOrganizationId, Name = "Monday off", Monday = [] };
            db.WorkWeekProfiles.Add(branchProfile);
            var branch = await db.Branches.SingleAsync(b => b.Id == DefaultBranchId);
            branch.WorkWeekProfileId = branchProfile.Id;
            await db.SaveChangesAsync();
            var sync = Service(db);
            (await sync.RecalculateDailyTimesheetAsync(DefaultOrganizationId, DefaultEmployeeId, WorkDate))
                .Status.ShouldBe(AttendanceStatus.RestDay);

            var overrideProfile = new WorkWeekProfile
                { OrganizationId = DefaultOrganizationId, Name = "Working Monday" };
            db.WorkWeekProfiles.Add(overrideProfile);
            var assignment = await db.EmployeeAssignments.SingleAsync(a => a.EmployeeId == DefaultEmployeeId);
            assignment.WorkWeekProfileId = overrideProfile.Id;
            await db.SaveChangesAsync();
            (await sync.RecalculateDailyTimesheetAsync(DefaultOrganizationId, DefaultEmployeeId, WorkDate))
                .Status.ShouldBe(AttendanceStatus.Absent);
        });
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Recalculate_OrganizationOrBranchHoliday_WithNoPresence_IsHoliday(bool branchOnly)
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.PublicHolidays.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = branchOnly ? DefaultBranchId : null,
                    Date = WorkDate, Name = "Holiday", Type = PublicHolidayType.Mandatory
                });
            await db.SaveChangesAsync();
            var sheet = await Service(db).RecalculateDailyTimesheetAsync(
                            DefaultOrganizationId,
                            DefaultEmployeeId,
                            WorkDate);
            sheet.Status.ShouldBe(AttendanceStatus.Holiday);
            sheet.HoursWorked.ShouldBe(0);
        });
    }

    [Fact]
    public async Task Recalculate_DeletedSessionAndHoliday_DoNotAffectRollup()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var session = Session(8, 9);
            var holiday = new PublicHoliday
                { OrganizationId = DefaultOrganizationId, Date = WorkDate, Name = "Deleted holiday" };
            db.AttendanceSessions.Add(session);
            db.PublicHolidays.Add(holiday);
            await db.SaveChangesAsync();
            db.AttendanceSessions.Remove(session);
            db.PublicHolidays.Remove(holiday);
            await db.SaveChangesAsync();
        });
        await ExecuteDbContextAsync(async db =>
        {
            var sheet = await Service(db).RecalculateDailyTimesheetAsync(
                            DefaultOrganizationId,
                            DefaultEmployeeId,
                            WorkDate);
            sheet.HoursWorked.ShouldBe(0);
            sheet.Status.ShouldBe(AttendanceStatus.Absent);
        });
    }
}