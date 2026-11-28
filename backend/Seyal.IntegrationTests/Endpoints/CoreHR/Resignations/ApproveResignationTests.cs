using System.Net;
using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Domain.Services.Payroll;
using Seyal.Features.Approvals;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Resignations;

public class ApproveResignationTests(SeyalAppFixture app) : ResignationTestBase(app)
{
    [Fact]
    public async Task ApproveResignation_ValidRequest_SchedulesExitAndCreatesSeparation()
    {
        var request = await ApproveAsync(await SubmitAsync(15), true);
        request.Status.ShouldBe(ResignationStatus.Approved);
        request.ApprovedLastWorkingDay.ShouldBe(Today.AddDays(15));
        request.WaiveNoticeShortfall.ShouldBeTrue();
        request.EmployeeSeparationId.ShouldNotBeNull();
        await ExecuteDbContextAsync(async db =>
        {
            var employee = await db.Employees.AsNoTracking().SingleAsync(e => e.Id == DefaultEmployeeId);
            employee.ExitDate.ShouldBe(Today.AddDays(15));
            employee.Status.ShouldBe(EmployeeStatus.Active);
            var separation =
                await db.EmployeeSeparations.AsNoTracking().SingleAsync(s => s.Id == request.EmployeeSeparationId);
            separation.SeparationType.ShouldBe(SeparationType.Resignation);
            separation.NoticeDate.ShouldBe(Today);
            separation.SettlementDone.ShouldBeFalse();
            var notice = await ResignationSettlement.ResolveAsync(db, DefaultEmployeeId, 999, 0, default);
            notice.RequiredDays.ShouldBe(0);
            notice.ServedDays.ShouldBe(15);
        });
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task ApproveResignation_OwnRequest_RequiresGlobalApprovalPermission(bool global)
    {
        var request = await SubmitAsync();
        var client = CreateIdempotentClient(request.ConcurrencyToken);
        client.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.ResignationsApprove);
        client.DefaultRequestHeaders.Add(
            "X-Test-PermissionScopes",
            JsonSerializer.Serialize(
                new[]
                    { new PermissionScopeClaim(AppPermissions.ResignationsApprove, global, [DefaultBranchId]) }));
        var (response, _) =
            await client.ReviewAsync<EmptyResponse>(
                this,
                ApprovalRequestType.Resignation,
                ApprovalDecision.Approve,
                false,
                new() { Id = request.Id });
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await FindEntityAsync<Employee>(DefaultEmployeeId))!.ExitDate.HasValue.ShouldBeFalse();
    }

    [Fact]
    public async Task ApproveResignation_StaleToken_ReturnsPreconditionFailedWithoutSideEffects()
    {
        var request = await SubmitAsync();
        var (response, _) = await (await CreateApproverClientAsync("1"))
                                .ReviewAsync<EmptyResponse>(
                                    this,
                                    ApprovalRequestType.Resignation,
                                    ApprovalDecision.Approve,
                                    false,
                                    new() { Id = request.Id });
        response.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        (await FindEntityAsync<Employee>(DefaultEmployeeId))!.ExitDate.ShouldBeNull();
        await ExecuteDbContextAsync(async db => (await db.EmployeeSeparations.AsNoTracking().CountAsync()).ShouldBe(0));
    }

    [Fact]
    public async Task ApproveResignation_WithFutureLeaveAndWfh_CancelsRequestsAndRefundsBalances()
    {
        var request = await SubmitAsync(10);
        await ExecuteDbContextAsync(async db =>
        {
            db.LeaveBalances.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    LeaveType = LeaveType.Earned,
                    Balance = 4
                });
            db.LeaveRequests.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    StartDate = Today.AddDays(15),
                    EndDate = Today.AddDays(16), TotalDays = 2, Type = LeaveType.Earned, Status = RequestStatus.Approved
                });
            var balance = new WfhBalance
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, PeriodStart = Today,
                PeriodEnd = Today.AddDays(30), AllottedDays = 10, PendingDays = 1
            };
            db.WfhBalances.Add(balance);
            db.WfhRequests.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    StartDate = Today.AddDays(20),
                    EndDate = Today.AddDays(20), TotalDays = 1,
                    Allocations =
                        [new() { OrganizationId = DefaultOrganizationId, WfhBalanceId = balance.Id, Days = 1 }]
                });
            await db.SaveChangesAsync();
        });
        await ApproveAsync(request);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.LeaveRequests.AsNoTracking().SingleAsync()).Status.ShouldBe(RequestStatus.Cancelled);
            (await db.LeaveBalances.AsNoTracking().SingleAsync()).Balance.ShouldBe(6);
            (await db.LeaveTransactions.AsNoTracking().SingleAsync()).Change.ShouldBe(2);
            (await db.WfhRequests.AsNoTracking().SingleAsync()).Status.ShouldBe(RequestStatus.Cancelled);
            (await db.WfhBalances.AsNoTracking().SingleAsync()).PendingDays.ShouldBe(0);
        });
    }

    [Fact]
    public async Task ApproveResignation_WithSpanningLeave_ReturnsConflictWithoutSideEffects()
    {
        var request = await SubmitAsync(10);
        await ExecuteDbContextAsync(async db =>
        {
            db.LeaveRequests.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    StartDate = Today.AddDays(9), EndDate = Today.AddDays(11), TotalDays = 3
                });
            await db.SaveChangesAsync();
        });
        var (response, _) = await (await CreateApproverClientAsync(request.ConcurrencyToken))
                                .ReviewAsync<EmptyResponse>(
                                    this,
                                    ApprovalRequestType.Resignation,
                                    ApprovalDecision.Approve,
                                    false,
                                    new() { Id = request.Id });
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await FindEntityAsync<Employee>(DefaultEmployeeId))!.ExitDate.ShouldBeNull();
        (await FindEntityAsync<ResignationRequest>(request.Id))!.Status.ShouldBe(ResignationStatus.Pending);
    }

    [Fact]
    public async Task ApproveResignation_AssignedReviewer_FinalizesRequiredExitDependencies()
    {
        var request = await SubmitAsync();
        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Destination", Code = "DST" };
            db.Branches.Add(branch);
            var assignment = await db.EmployeeAssignments.SingleAsync(a => a.EmployeeId == DefaultEmployeeId);
            assignment.EffectiveTo = Today.AddDays(10);
            db.EmployeeAssignments.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, BranchId = branch.Id,
                    EffectiveFrom = Today.AddDays(10)
                });
            db.LeaveRequests.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    StartDate = Today.AddDays(40), EndDate = Today.AddDays(40), TotalDays = 1
                });
            await db.SaveChangesAsync();
        });
        var client = await CreateApproverClientAsync(request.ConcurrencyToken);
        client.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.ResignationsApprove);
        client.DefaultRequestHeaders.Add(
            "X-Test-PermissionScopes",
            JsonSerializer.Serialize(
                new[]
                    { new PermissionScopeClaim(AppPermissions.ResignationsApprove, false, [DefaultBranchId]) }));
        var (response, _) =
            await client.ReviewAsync<EmptyResponse>(
                this,
                ApprovalRequestType.Resignation,
                ApprovalDecision.Approve,
                false,
                new() { Id = request.Id });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.LeaveRequests.AsNoTracking().SingleAsync()).Status.ShouldBe(RequestStatus.Cancelled);
            (await db.EmployeeSeparations.AsNoTracking().CountAsync()).ShouldBe(1);
            (await db.ResignationRequests.AsNoTracking().SingleAsync()).Status.ShouldBe(ResignationStatus.Approved);
        });
    }
}