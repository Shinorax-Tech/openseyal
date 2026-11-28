using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Seyal.Domain.Entities.Announcements;
using Seyal.Domain.Enums;
using Seyal.Features.Announcements;
using Seyal.Features.Notifications.Handlers;
using Seyal.Features.Notifications.Jobs;
using Seyal.Features.Notifications.Templates;
using Seyal.IntegrationTests.Endpoints.Announcements;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Notifications.Announcements;

public class AnnouncementPublishedHandlerTests(SeyalAppFixture app) : AnnouncementTestBase(app)
{
    [Theory, InlineData(true), InlineData(false)]
    public async Task AnnouncementPublished_OrganizationalAudience_OnlyNotifiesMatchingEmployees(bool branchAudience)
    {
        var queue = new Mock<IAnnouncementNotificationQueue>();
        SeyalAppFixture.AnnouncementNotificationQueues[TestExecutionId] = queue.Object;
        var branch = await BranchAsync();
        var department = await DepartmentAsync(branch);
        var recipient = await EmployeeAsync(branch, department);
        await EmployeeAsync(branch);
        var a = await SeedAsync(
                    all: false,
                    branches: branchAudience ? [branch] : null,
                    departments: branchAudience ? null : [department]);
        await DispatchAsync(a.Id);
        queue.Verify(q => q.PushAsync(It.Is<SendPushCommand>(c => c.EmployeeId == recipient)), Times.Once);
        queue.Verify(q => q.PushAsync(It.IsAny<SendPushCommand>()), Times.Exactly(branchAudience ? 2 : 1));
        queue.Verify(q => q.EmailAsync(It.IsAny<SendEmailCommand>()), Times.Exactly(branchAudience ? 2 : 1));
    }

    [Fact]
    public async Task AnnouncementPublished_DesignationAudience_OnlyNotifiesMatchingEmployees()
    {
        var queue = new Mock<IAnnouncementNotificationQueue>();
        SeyalAppFixture.AnnouncementNotificationQueues[TestExecutionId] = queue.Object;
        var department = await DepartmentAsync();
        var designation = await DesignationAsync(department);
        var manager = await EmployeeAsync(department: department, designation: designation);
        await EmployeeAsync(department: department, designation: await DesignationAsync(department, "Engineer"));
        var a = await SeedAsync(all: false, departments: [department], designations: [designation]);
        await DispatchAsync(a.Id);
        queue.Verify(q => q.PushAsync(It.Is<SendPushCommand>(c => c.EmployeeId == manager)), Times.Once);
        queue.Verify(q => q.PushAsync(It.IsAny<SendPushCommand>()), Times.Once);
        queue.Verify(q => q.EmailAsync(It.IsAny<SendEmailCommand>()), Times.Once);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task AnnouncementReadAndInboxFanoutShareReceiptRegardlessOfOrder(bool readFirst)
    {
        SeyalAppFixture.AnnouncementNotificationQueues[TestExecutionId] = Mock.Of<IAnnouncementNotificationQueue>();
        var announcement = await SeedAsync();
        if (!readFirst)
            await DispatchAsync(announcement.Id);

        using var client = CreateIdempotentClient(announcement.xmin.ToString());
        var (response, receipt) = await client.POSTAsync<MarkAnnouncementReadEndpoint, AnnouncementActionRequest,
                                      AnnouncementReceiptResponse>(new() { Id = announcement.Id });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        if (readFirst)
            await DispatchAsync(announcement.Id);

        var row = await ExecuteDbContextAsync(db => db.InAppNotifications.SingleAsync(n =>
                      n.EmployeeId == DefaultEmployeeId && n.EntityId == announcement.Id));
        row.ReadAt.ShouldBe(receipt.ReadAt);
        row.SeenAt.ShouldBe(receipt.ReadAt);
    }

    private async Task DispatchAsync(Guid id)
    {
        var handler = new AnnouncementPublishedHandler(
            App.Services.GetRequiredService<IServiceScopeFactory>(),
            Mock.Of<ILogger<AnnouncementPublishedHandler>>());
        await handler.HandleAsync(new(DefaultOrganizationId, id), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task AnnouncementPublished_UsesPreferencesAndEscapesText()
    {
        var queue = new Mock<IAnnouncementNotificationQueue>();
        SeyalAppFixture.AnnouncementNotificationQueues[TestExecutionId] = queue.Object;
        await ExecuteDbContextAsync(async db =>
        {
            var employee = await db.Employees.SingleAsync(e => e.Id == DefaultEmployeeId);
            employee.NotificationPreferences = new()
            {
                Preferences = new()
                    { [nameof(NotificationEventType.AnnouncementPublished)] = new() { Email = true, PushApi = false } }
            };
            await db.SaveChangesAsync();
        });
        var a = await SeedAsync();
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Announcements.SingleAsync(x => x.Id == a.Id)).Title = "<script>unsafe</script>";
            await db.SaveChangesAsync();
        });
        await DispatchAsync(a.Id);
        queue.Verify(
            q => q.EmailAsync(
                It.Is<SendEmailCommand>(c => c.Body.Contains("&lt;script&gt;") && !c.Body.Contains("<script>"))),
            Times.Once);
        queue.Verify(q => q.PushAsync(It.IsAny<SendPushCommand>()), Times.Never);
        var notification =
            await ExecuteDbContextAsync(db => db.InAppNotifications.SingleAsync(n => n.EntityId == a.Id));
        notification.Title.ShouldBe("Announcement: <script>unsafe</script>");
        notification.Body.ShouldStartWith("<script>unsafe</script> A new announcement is available.");
        TemplateCatalog.Get(NotificationEventType.AnnouncementPublished).Variables.Select(v => v.Name)
                       .ShouldBe(["Title", "AnnouncementId", "RequiresAcknowledgment"]);
    }

    [Fact]
    public async Task AnnouncementPublished_OrganizationAudience_IsBatchedWithoutDuplicates()
    {
        var queue = new Mock<IAnnouncementNotificationQueue>();
        SeyalAppFixture.AnnouncementNotificationQueues[TestExecutionId] = queue.Object;
        await EmployeeAsync();
        await EmployeeAsync();
        var a = await SeedAsync();
        await DispatchAsync(a.Id);
        queue.Verify(q => q.EmailAsync(It.IsAny<SendEmailCommand>()), Times.Exactly(3));
        queue.Verify(q => q.PushAsync(It.IsAny<SendPushCommand>()), Times.Exactly(3));
        await DispatchAsync(a.Id);
        var rows =
            await ExecuteDbContextAsync(db => db.InAppNotifications.Where(n => n.EntityId == a.Id).ToListAsync());
        rows.Select(n => n.EmployeeId).Distinct().Count().ShouldBe(3);
        rows.Count.ShouldBe(3);
        rows.ShouldAllBe(n => n.Category == NotificationCategory.Announcements &&
                              n.ActionUrl == $"/announcements/{a.Id}");
    }

    [Fact]
    public async Task AnnouncementPublished_BranchOverride_UsesEachRecipientsCurrentBranch()
    {
        var queue = new Mock<IAnnouncementNotificationQueue>();
        SeyalAppFixture.AnnouncementNotificationQueues[TestExecutionId] = queue.Object;
        var second = await BranchAsync();
        await EmployeeAsync(second);
        await ExecuteDbContextAsync(async db =>
        {
            var branch = await db.Branches.SingleAsync(b => b.Id == DefaultBranchId);
            branch.NotificationOverrides = new()
            {
                Preferences = new()
                    { [nameof(NotificationEventType.AnnouncementPublished)] = new() { Email = false, PushApi = false } }
            };
            await db.SaveChangesAsync();
        });
        var a = await SeedAsync();
        await DispatchAsync(a.Id);
        queue.Verify(q => q.EmailAsync(It.IsAny<SendEmailCommand>()), Times.Once);
        queue.Verify(q => q.PushAsync(It.Is<SendPushCommand>(c => c.EmployeeId != DefaultEmployeeId)), Times.Once);
    }

    [Fact]
    public async Task AnnouncementPublished_EndpointEmitsEventAfterCommit()
    {
        var received = new TaskCompletionSource<SendEmailCommand>(TaskCreationOptions.RunContinuationsAsynchronously);
        var queue = new Mock<IAnnouncementNotificationQueue>();
        queue.Setup(q => q.EmailAsync(It.IsAny<SendEmailCommand>()))
             .Callback<SendEmailCommand>(command => received.TrySetResult(command)).Returns(Task.CompletedTask);
        SeyalAppFixture.AnnouncementNotificationQueues[TestExecutionId] = queue.Object;
        var a = await PublishAsync(await CreateAsync());
        var command = await received.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        command.Body.ShouldContain(a.Title);
        (await FindEntityAsync<Announcement>(a.Id))!.Status.ShouldBe(AnnouncementStatus.Published);
        queue.Verify(q => q.EmailAsync(It.IsAny<SendEmailCommand>()), Times.Once);
    }
}