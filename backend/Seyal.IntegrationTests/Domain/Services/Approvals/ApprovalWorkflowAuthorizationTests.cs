using System.Data.Common;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Moq;
using Seyal.Data;
using Seyal.Domain.Common;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Domain.Services.Approvals;
using Seyal.Features.Approvals;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services.Approvals;

public class ApprovalWorkflowAuthorizationTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task AssignedApproverWithoutAdministrativeScope_CanFinalizeThroughWorkflow()
    {
        var request = await SubmitAsync(ApprovalRequestType.Leave);
        (await DecideAsync(ApprovalRequestType.Leave, request.Id, request.Token)).StatusCode
            .ShouldBe(HttpStatusCode.OK);
        var token = await TokenAsync(ApprovalRequestType.Leave, request.Id);
        await ExecuteDbContextAsync(async source =>
        {
            var actor = new Mock<ICurrentUserService> { CallBase = true };
            actor.SetupGet(u => u.OrganizationId)
                 .Returns(DefaultOrganizationId);
            actor.SetupGet(u => u.EmployeeId)
                 .Returns(SecondApproverId);
            actor.SetupGet(u => u.UserId)
                 .Returns(SecondApproverUserId);
            actor.SetupGet(u => u.IsAuthenticated)
                 .Returns(true);
            actor.Setup(u => u.GetScope(It.IsAny<string>()))
                 .Returns(UserPermissionScope.None);
            var clock = SeyalAppFixture.TimeProviderDictionary[TestExecutionId];
            await using var db = new AppDbContext(
                (DbContextOptions<AppDbContext>)source.GetService<IDbContextOptions>(),
                actor.Object,
                clock);
            var workflow = new ApprovalWorkflow(
                db,
                actor.Object,
                clock,
                Mock.Of<ITimezoneService>(),
                Mock.Of<IAttendanceTimesheetSyncService>());
            await workflow.DecideAsync(
                new(
                    await CurrentApprovalIdAsync(ApprovalRequestType.Leave, request.Id),
                    token,
                    ApprovalDecision.Approve,
                    null,
                    null,
                    false),
                default);
        });
        await ExecuteDbContextAsync(async db =>
        {
            (await db.AttendanceSessions.CountAsync()).ShouldBe(0);
            (await db.LeaveTransactions.CountAsync()).ShouldBe(1);
            (await db.LeaveRequests.AsNoTracking()
                     .SingleAsync()).Status.ShouldBe(RequestStatus.Approved);
            (await db.RequestApprovalSteps.CountAsync(s => s.Status == ApprovalStepStatus.Pending)).ShouldBe(0);
        });
    }

    [Theory, InlineData(false, false), InlineData(true, false), InlineData(false, true), InlineData(true, true)]
    public async Task UnauthorizedOverride_IsRejectedBeforeStartingTransaction(bool hasOverride, bool hasWorkflow)
    {
        var request = await SubmitAsync(ApprovalRequestType.Leave);
        await ExecuteDbContextAsync(async source =>
        {
            var actor = new Mock<ICurrentUserService> { CallBase = true };
            actor.SetupGet(u => u.OrganizationId).Returns(DefaultOrganizationId);
            actor.SetupGet(u => u.EmployeeId).Returns(DefaultApproverId);
            actor.SetupGet(u => u.UserId).Returns(DefaultApproverUserId);
            actor.SetupGet(u => u.IsAuthenticated).Returns(true);

            // Even an assigned approver must have both permissions covering captured ownership.
            var outsideScope = new UserPermissionScope(false, new HashSet<Guid> { Guid.NewGuid() });
            actor.Setup(u => u.GetScope(AppPermissions.ApprovalsOverride))
                 .Returns(hasOverride ? outsideScope : UserPermissionScope.None);
            actor.Setup(u => u.GetScope(AppPermissions.LeavesApprove))
                 .Returns(hasWorkflow ? new(true, new HashSet<Guid>()) : UserPermissionScope.None);
            var interceptor = new TransactionCounter();
            var options = new DbContextOptionsBuilder<AppDbContext>(
                              (DbContextOptions<AppDbContext>)source.GetService<IDbContextOptions>())
                          .AddInterceptors(interceptor).Options;
            var clock = SeyalAppFixture.TimeProviderDictionary[TestExecutionId];
            await using var db = new AppDbContext(options, actor.Object, clock);
            var workflow = new ApprovalWorkflow(
                db,
                actor.Object,
                clock,
                Mock.Of<ITimezoneService>(),
                Mock.Of<IAttendanceTimesheetSyncService>());

            var approvalId = await CurrentApprovalIdAsync(ApprovalRequestType.Leave, request.Id);
            var error = await Should.ThrowAsync<ApiException>(() => workflow.DecideAsync(
                            new(
                                approvalId,
                                request.Token,
                                ApprovalDecision.Approve,
                                "Administrative override",
                                null,
                                true),
                            default));

            error.StatusCode.ShouldBe(hasOverride && hasWorkflow ? 404 : 403);
            interceptor.Count.ShouldBe(0);
        });
    }

    private sealed class TransactionCounter : DbTransactionInterceptor
    {
        public int Count { get; private set; }

        public override ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(DbConnection connection,
            TransactionStartingEventData eventData,
            InterceptionResult<DbTransaction> result,
            CancellationToken cancellationToken = default)
        {
            Count++;

            return ValueTask.FromResult(result);
        }
    }
}