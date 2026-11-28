using System.Net;
using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;
using Seyal.Features.Attendance.Regularizations;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Regularizations;

public class ApproveRegularizationEndpointTests(SeyalAppFixture app) : RegularizationTestBase(app)
{
    [Fact]
    public async Task NewSessionPreservesSubmissionTimezoneWhenBranchTimezoneChanges()
    {
        var request = await SubmitAsync();
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Branches.SingleAsync(b => b.Id == DefaultBranchId)).Timezone = "Asia/Kolkata";
            await db.SaveChangesAsync();
        });
        var (http, _) = await (await CreateApproverClientAsync(request.ConcurrencyToken))
                            .ReviewAsync<RegularizationResponse>(
                                this,
                                ApprovalRequestType.AttendanceRegularization,
                                ApprovalDecision.Approve,
                                false,
                                new() { Id = request.Id, IfMatch = $"\"{request.ConcurrencyToken}\"" });
        http.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ExecuteDbContextAsync(db => db.AttendanceSessions.SingleAsync())).Timezone.ShouldBe("UTC");
    }

    [Fact]
    public async Task ApprovalCreatesSessionTimesheetAndAudits()
    {
        var request = await SubmitAsync();
        var (http, body) =
            await (await CreateApproverClientAsync(request.ConcurrencyToken))
                .ReviewAsync<RegularizationResponse>(
                    this,
                    ApprovalRequestType.AttendanceRegularization,
                    ApprovalDecision.Approve,
                    false,
                    new() { Id = request.Id, IfMatch = $"\"{request.ConcurrencyToken}\"" });
        http.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.Status.ShouldBe(RequestStatus.Approved);
        body.SessionId.ShouldBeNull();
        body.ResultingSessionId.ShouldNotBeNull();
        body.ApprovedById.ShouldNotBeNull();
        http.Headers.ETag.ShouldNotBeNull();
        await ExecuteDbContextAsync(async db =>
        {
            var session = await db.AttendanceSessions.SingleAsync();
            session.TotalMinutes.ShouldBe(480);
            var sheet = await db.TimeSheets.SingleAsync();
            sheet.HoursWorked.ShouldBe(8m);
            sheet.Status.ShouldBe(AttendanceStatus.Present);
            (await db.AuditLogs.CountAsync(a => a.EntityId == request.Id.ToString())).ShouldBe(2);
        });
    }

    [Fact]
    public async Task CorrectionUpdatesExistingSessionAndRecalculatesAllDailySessions()
    {
        var target = await SeedSessionAsync(9, 12);
        await SeedSessionAsync(14);
        var request = await SubmitAsync(Input(start: 8, end: 13, session: target.Id));
        var (http, _) = await (await CreateApproverClientAsync(request.ConcurrencyToken))
                            .ReviewAsync<RegularizationResponse>(
                                this,
                                ApprovalRequestType.AttendanceRegularization,
                                ApprovalDecision.Approve,
                                false,
                                new() { Id = request.Id, IfMatch = $"\"{request.ConcurrencyToken}\"" });
        http.StatusCode.ShouldBe(HttpStatusCode.OK);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.AttendanceSessions.CountAsync()).ShouldBe(2);
            (await db.AttendanceSessions.SingleAsync(s => s.Id == target.Id)).TotalMinutes.ShouldBe(300);
            (await db.TimeSheets.SingleAsync()).HoursWorked.ShouldBe(8m);
        });
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task ChangedOrDeletedTargetCannotBeApproved(bool deleted)
    {
        var session = await SeedSessionAsync();
        var request = await SubmitAsync(Input(start: 8, end: 17, session: session.Id));
        await ExecuteDbContextAsync(async db =>
        {
            var stored = await db.AttendanceSessions.SingleAsync();

            if (deleted)
                stored.DeletedAt = Clock.Object.GetUtcNow().UtcDateTime;
            else
            {
                stored.CheckOut = stored.CheckOut!.Value.AddMinutes(-30);
                stored.TotalMinutes = 450;
            }
            await db.SaveChangesAsync();
        });
        var (http, _) = await (await CreateApproverClientAsync(request.ConcurrencyToken))
                            .ReviewAsync<EmptyResponse>(
                                this,
                                ApprovalRequestType.AttendanceRegularization,
                                ApprovalDecision.Approve,
                                false,
                                new() { Id = request.Id, IfMatch = $"\"{request.ConcurrencyToken}\"" });
        http.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await FindEntityAsync<AttendanceRegularizationRequest>(request.Id))!.Status.ShouldBe(RequestStatus.Pending);
        (await ExecuteDbContextAsync(db => db.TimeSheets.CountAsync())).ShouldBe(0);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task SelfApprovalRequiresGlobalManage(bool global)
    {
        var request = await SubmitAsync();
        var client = CreateIdempotentClient(request.ConcurrencyToken);
        client.DefaultRequestHeaders.Add(
            "X-Test-PermissionScopes",
            JsonSerializer.Serialize(
                new[] { new PermissionScopeClaim(AppPermissions.AttendanceManage, global, [DefaultBranchId]) }));
        var (http, _) =
            await client.ReviewAsync<EmptyResponse>(
                this,
                ApprovalRequestType.AttendanceRegularization,
                ApprovalDecision.Approve,
                false,
                new() { Id = request.Id, IfMatch = $"\"{request.ConcurrencyToken}\"" });
        http.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ExecuteDbContextAsync(db => db.AttendanceSessions.CountAsync())).ShouldBe(0);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task ApprovalAllowsLaterReviewButRechecksPolicy(bool expired)
    {
        var request = await SubmitAsync();

        if (expired)
            Clock.Setup(c => c.GetUtcNow()).Returns(new DateTimeOffset(2026, 10, 17, 0, 0, 0, TimeSpan.Zero));
        else
        {
            await ExecuteDbContextAsync(async db =>
            {
                (await db.AttendancePolicies.SingleAsync()).AllowEmployeeRegularization = false;
                await db.SaveChangesAsync();
            });
        }
        var (http, _) = await (await CreateApproverClientAsync(request.ConcurrencyToken))
                            .ReviewAsync<EmptyResponse>(
                                this,
                                ApprovalRequestType.AttendanceRegularization,
                                ApprovalDecision.Approve,
                                false,
                                new() { Id = request.Id, IfMatch = $"\"{request.ConcurrencyToken}\"" });
        http.StatusCode.ShouldBe(expired ? HttpStatusCode.OK : HttpStatusCode.Conflict);
        (await FindEntityAsync<AttendanceRegularizationRequest>(request.Id))!.Status.ShouldBe(
            expired ? RequestStatus.Approved : RequestStatus.Pending);
        (await ExecuteDbContextAsync(db => db.AttendanceSessions.CountAsync())).ShouldBe(expired ? 1 : 0);
    }

    [Fact]
    public async Task NewOverlapAtApprovalRollsBackRequestAndTimesheet()
    {
        var request = await SubmitAsync();
        await SeedSessionAsync();
        var (http, _) = await (await CreateApproverClientAsync(request.ConcurrencyToken))
                            .ReviewAsync<EmptyResponse>(
                                this,
                                ApprovalRequestType.AttendanceRegularization,
                                ApprovalDecision.Approve,
                                false,
                                new() { Id = request.Id, IfMatch = $"\"{request.ConcurrencyToken}\"" });
        http.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await FindEntityAsync<AttendanceRegularizationRequest>(request.Id))!.Status.ShouldBe(RequestStatus.Pending);
        (await ExecuteDbContextAsync(db => db.TimeSheets.CountAsync())).ShouldBe(0);
    }

    [Fact]
    public async Task ConcurrentApprovalsApplyOnlyOnce()
    {
        var request = await SubmitAsync();
        var statuses = await Task.WhenAll(
                           Enumerable.Range(0, 2).Select(async _ =>
                           {
                               var (http, _) = await (await CreateApproverClientAsync(request.ConcurrencyToken))
                                                   .ReviewAsync<EmptyResponse>(
                                                       this,
                                                       ApprovalRequestType.AttendanceRegularization,
                                                       ApprovalDecision.Approve,
                                                       false,
                                                       new()
                                                       {
                                                           Id = request.Id, IfMatch = $"\"{request.ConcurrencyToken}\""
                                                       });

                               return (int)http.StatusCode;
                           }));
        statuses.Order().ShouldBe([200, 409]);
        (await ExecuteDbContextAsync(db => db.AttendanceSessions.CountAsync())).ShouldBe(1);
    }

    [Fact]
    public async Task SupervisorCanApproveWithoutAttendancePermission()
    {
        var request = await SubmitAsync();
        var client = await CreateApproverClientAsync(request.ConcurrencyToken);
        var actor = Guid.Parse(client.DefaultRequestHeaders.GetValues("X-Test-EmployeeId").Single());
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Employees.SingleAsync(e => e.Id == DefaultEmployeeId)).Supervisors.Add(
                new() { OrganizationId = DefaultOrganizationId, SupervisorId = actor });
            await db.SaveChangesAsync();
        });
        client.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        var (http, _) =
            await client.ReviewAsync<RegularizationResponse>(
                this,
                ApprovalRequestType.AttendanceRegularization,
                ApprovalDecision.Approve,
                false,
                new() { Id = request.Id, IfMatch = $"\"{request.ConcurrencyToken}\"" });
        http.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task OpenSessionOnApprovedWfhDayHasZeroHoursAndWfhStatus()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.WfhRequests.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, StartDate = Today,
                    EndDate = Today,
                    Status = RequestStatus.Approved, Reason = "Remote"
                });
            await db.SaveChangesAsync();
        });
        var input = Input();
        input.CheckOutTime = null;
        var request = await SubmitAsync(input);
        var (http, _) = await (await CreateApproverClientAsync(request.ConcurrencyToken))
                            .ReviewAsync<RegularizationResponse>(
                                this,
                                ApprovalRequestType.AttendanceRegularization,
                                ApprovalDecision.Approve,
                                false,
                                new() { Id = request.Id, IfMatch = $"\"{request.ConcurrencyToken}\"" });
        http.StatusCode.ShouldBe(HttpStatusCode.OK);
        var sheet = await ExecuteDbContextAsync(db => db.TimeSheets.SingleAsync());
        sheet.HoursWorked.ShouldBe(0m);
        sheet.Status.ShouldBe(AttendanceStatus.WorkFromHome);
    }
}