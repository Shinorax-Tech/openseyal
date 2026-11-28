using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Seyal.Domain.Common;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Domain.Services.Payroll;
using Seyal.Features.Approvals;
using Seyal.Features.CoreHR.Resignations;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Handlers;
using Seyal.Features.Notifications.Handlers.Resignations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Resignations;

public class ApproveResignationWithdrawalTests(SeyalAppFixture app) : ResignationTestBase(app)
{
    [Fact]
    public async Task WithdrawalRequestUsesCoreHrForRequesterAndApprovalsForReviewer()
    {
        var accepted = await ApproveAsync(await SubmitAsync());
        using var client = CreateIdempotentClient(accepted.ConcurrencyToken);
        var (response, pending) = await client.POSTAsync<WithdrawMyResignationEndpoint, WithdrawMyResignationRequest,
                                      ResignationResponse>(new() { Id = accepted.Id, Reason = "Retained" });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        pending.Status.ShouldBe(ResignationStatus.WithdrawalPending);

        var ct = TestContext.Current.CancellationToken;
        var roundId = await ExecuteDbContextAsync(db => db.ApprovalRounds
                                                          .Where(r => r.TargetRequestId == pending.Id &&
                                                                      r.IsCurrent &&
                                                                      r.Purpose == ApprovalPurpose.Withdrawal)
                                                          .Select(r => r.Id).SingleAsync(ct));
        var handler = new ResignationWithdrawalRequestedHandler(
            App.Services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<BaseNotificationHandler<ResignationWithdrawalRequestedEvent>>.Instance);
        await handler.HandleAsync(
            new()
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, EmployeeId = DefaultEmployeeId,
                ResignationId = pending.Id, LastWorkingDay = accepted.ApprovedLastWorkingDay!.Value, Reason = "Retained"
            },
            ct);

        var receipts = await ExecuteDbContextAsync(db => db.InAppNotifications
                                                           .Where(n => n.EventType ==
                                                                       NotificationEventType
                                                                           .ResignationWithdrawalRequested &&
                                                                       n.EntityId == roundId)
                                                           .ToDictionaryAsync(n => n.EmployeeId, ct));
        receipts.Count.ShouldBe(2);
        var self = receipts[DefaultEmployeeId];
        self.Category.ShouldBe(NotificationCategory.CoreHR);
        self.ActorEmployeeId.ShouldBeNull();
        self.ActionUrl.ShouldBe($"/my-profile?myResignation={pending.Id}");

        var reviewer = receipts[DefaultApproverId];
        reviewer.Category.ShouldBe(NotificationCategory.Approvals);
        reviewer.ActorEmployeeId.ShouldBe(DefaultEmployeeId);
        reviewer.ActionUrl.ShouldBe($"/approvals?approvalId={roundId}");
    }

    [Fact]
    public async Task ApproveResignationWithdrawal_ValidRequest_ReversesExitAndSoftDeletesSeparation()
    {
        var approved = await ApproveAsync(await SubmitAsync());
        var (response, pending) = await CreateIdempotentClient(approved.ConcurrencyToken)
                                      .POSTAsync<WithdrawMyResignationEndpoint, WithdrawMyResignationRequest,
                                          ResignationResponse>(new() { Id = approved.Id, Reason = "Retained" });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        pending.Status.ShouldBe(ResignationStatus.WithdrawalPending);
        (await FindEntityAsync<Employee>(DefaultEmployeeId))!.ExitDate.ShouldBe(approved.ApprovedLastWorkingDay);
        await ExecuteDbContextAsync(async db =>
        {
            await Should.ThrowAsync<ApiException>(()
                => ResignationSettlement.ResolveAsync(db, DefaultEmployeeId, 30, 0, default));
        });
        var (review, withdrawn) = await (await CreateApproverClientAsync(pending.ConcurrencyToken))
                                      .ReviewAsync<ResignationResponse>(
                                          this,
                                          ApprovalRequestType.Resignation,
                                          ApprovalDecision.Approve,
                                          false,
                                          new() { Id = pending.Id });
        review.StatusCode.ShouldBe(HttpStatusCode.OK, await review.Content.ReadAsStringAsync());
        withdrawn.Status.ShouldBe(ResignationStatus.Withdrawn);
        (await FindEntityAsync<Employee>(DefaultEmployeeId))!.ExitDate.ShouldBeNull();
        await ExecuteDbContextAsync(async db =>
        {
            (await db.EmployeeSeparations.AsNoTracking().CountAsync()).ShouldBe(0);
            (await db.EmployeeSeparations.IgnoreQueryFilters(["SoftDelete"]).AsNoTracking().SingleAsync()).DeletedAt
                .ShouldNotBeNull();
        });
    }
}