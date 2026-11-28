using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Notifications;
using Seyal.Domain.Enums;
using Seyal.Domain.Services.Approvals;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Handlers;
using Seyal.Features.Notifications.Handlers.Attendance;
using Seyal.Features.Notifications.Models;
using Seyal.Features.Notifications.Services;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Notifications.Handlers.Attendance;

public class RegularizationRequestedHandlerTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task NotifiesMaterializedApproversWithCapturedBranch()
    {
        var supervisorClient = await CreateApproverClientAsync();
        var supervisor = Guid.Parse(supervisorClient.DefaultRequestHeaders.GetValues("X-Test-EmployeeId").Single());
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Employees.SingleAsync(e => e.Id == DefaultEmployeeId)).Supervisors.Add(
                new() { OrganizationId = DefaultOrganizationId, SupervisorId = supervisor });
            var branch = await db.Branches.SingleAsync(b => b.Id == DefaultBranchId);
            branch.NotificationOverrides = new()
            {
                Preferences = new()
                {
                    [nameof(NotificationEventType.AttendanceRegularizationRequested)] =
                        new() { Email = false, PushApi = false }
                }
            };
            await db.SaveChangesAsync();
            var today = DateOnly.FromDateTime(App.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime);
            var request = new AttendanceRegularizationRequest
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                Date = today.AddDays(-1),
                CheckIn = DateTime.SpecifyKind(today.AddDays(-1).ToDateTime(new(9, 0)), DateTimeKind.Utc),
                Reason = "Forgot to punch"
            };
            db.AttendanceRegularizationRequests.Add(request);
            await db.SaveChangesAsync();
            await using var tx = await db.Database.BeginTransactionAsync();
            await new ApprovalExecutionEngine(db).MaterializeAsync(request, default);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            var handler = new Probe(App.Services.GetRequiredService<IServiceScopeFactory>());
            var ev = new RegularizationRequestedEvent
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, EmployeeId = DefaultEmployeeId,
                RequestId = request.Id, Date = request.Date, CheckIn = request.CheckIn
            };
            var targets = await handler.TargetsAsync(db, ev);
            targets.Select(t => t.EmployeeId).Order().ShouldBe(new[] { supervisor }.Order());
            targets.All(t => t.BranchId == DefaultBranchId).ShouldBeTrue();

            var ct = TestContext.Current.CancellationToken;
            var roundId = await db.ApprovalRounds.Where(r => r.TargetRequestId == request.Id)
                                  .Select(r => r.Id).SingleAsync(ct);
            await handler.HandleAsync(ev, ct);
            var notification = await db.InAppNotifications.SingleAsync(n => n.EmployeeId == supervisor, ct);
            notification.ActionUrl.ShouldBe($"/approvals?approvalId={roundId}");
        });
    }

    [Fact]
    public async Task WorkflowFanoutWritesEnabledRecipientsInOneBatch()
    {
        var ct = TestContext.Current.CancellationToken;
        await ExecuteDbContextAsync(async db =>
        {
            var targets = new List<TargetUser>
            {
                new(DefaultOrganizationId, Guid.NewGuid(), DefaultBranchId, "one@example.test", "One"),
                new(DefaultOrganizationId, Guid.NewGuid(), DefaultBranchId, "two@example.test", "Two"),
                new(DefaultOrganizationId, Guid.NewGuid(), DefaultBranchId, "three@example.test", "Three")
            };
            var resolver = new Mock<INotificationResolverService>();
            resolver.Setup(service => service.ResolvePreferencesAsync(
                        DefaultOrganizationId,
                        It.IsAny<Guid>(),
                        DefaultBranchId,
                        NotificationEventType.ManualPunchDeleted,
                        ct))
                    .ReturnsAsync((Guid _, Guid employeeId, Guid? _, NotificationEventType _, CancellationToken _) =>
                        new()
                        {
                            [NotificationChannel.InApp] = employeeId != targets[2].EmployeeId
                        });
            var renderer = new Mock<ITemplateRenderingService>();
            renderer.Setup(service => service.RenderAsync(
                        DefaultOrganizationId,
                        DefaultBranchId,
                        NotificationEventType.ManualPunchDeleted,
                        NotificationChannel.InApp,
                        It.IsAny<object>(),
                        ct))
                    .ReturnsAsync(new TemplateRenderResult("Title", "Body"));
            var writer = new Mock<IInAppNotificationService>();
            var batches = new List<InAppNotification[]>();
            writer.Setup(service => service.WriteAsync(It.IsAny<IReadOnlyCollection<InAppNotification>>(), ct))
                  .Callback<IReadOnlyCollection<InAppNotification>, CancellationToken>((rows, _)
                      => batches.Add(rows.ToArray()))
                  .Returns(Task.CompletedTask);
            using var services = new ServiceCollection().AddSingleton(db).AddSingleton(resolver.Object)
                                                        .AddSingleton(renderer.Object).AddSingleton(writer.Object)
                                                        .BuildServiceProvider();
            var handler = new FanoutProbe(services.GetRequiredService<IServiceScopeFactory>(), targets);

            await handler.HandleAsync(new() { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId }, ct);

            batches.Single().Select(n => n.EmployeeId).ShouldBe(targets.Take(2).Select(t => t.EmployeeId));
        });
    }

    [DontRegister]
    private sealed class FanoutProbe(IServiceScopeFactory scopes, List<TargetUser> targets)
        : BaseNotificationHandler<ManualPunchDeletedEvent>(
            scopes,
            NullLogger<BaseNotificationHandler<ManualPunchDeletedEvent>>.Instance)
    {
        protected override NotificationEventType EventType => NotificationEventType.ManualPunchDeleted;

        protected override Task<List<TargetUser>> GetTargetsAsync(AppDbContext db,
                                                                  ManualPunchDeletedEvent ev,
                                                                  CancellationToken ct)
            => Task.FromResult(targets);

        protected override Task<object> GetTemplatePayloadAsync(AppDbContext db,
                                                                ManualPunchDeletedEvent ev,
                                                                TargetUser target,
                                                                CancellationToken ct)
            => Task.FromResult<object>(new { });
    }

    [DontRegister]
    private sealed class Probe(IServiceScopeFactory factory) : RegularizationHandler<RegularizationRequestedEvent>(
        factory,
        NullLogger<BaseNotificationHandler<RegularizationRequestedEvent>>.Instance)
    {
        protected override NotificationEventType EventType => NotificationEventType.AttendanceRegularizationRequested;

        public Task<List<TargetUser>> TargetsAsync(AppDbContext db, RegularizationRequestedEvent ev)
            => GetTargetsAsync(db, ev, default);
    }
}