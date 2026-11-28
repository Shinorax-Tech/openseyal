using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Quartz;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Notifications;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Handlers;
using Seyal.Features.Notifications.Handlers.Attendance;
using Seyal.Features.Notifications.Inbox;
using Seyal.Features.Notifications.Services;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Notifications.Inbox;

public sealed class InboxTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private const string Route = "/api/v1/notifications/inbox";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task EmployeeRelationshipsHaveOneOrganizationForeignKeyPerRole()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var entity = db.Model.FindEntityType(typeof(InAppNotification))!;
            var foreignKeys = entity.GetForeignKeys().ToArray();
            foreignKeys.Length.ShouldBe(2);

            foreach (var foreignKey in foreignKeys)
            {
                foreignKey.PrincipalEntityType.ClrType.ShouldBe(typeof(Employee));
                foreignKey.PrincipalKey.Properties.Select(p => p.Name).ShouldBe(["Id", "OrganizationId"]);
                foreignKey.Properties.Select(p => p.Name).ShouldBe([foreignKey.Properties[0].Name, "OrganizationId"]);
                foreignKey.DeleteBehavior.ShouldBe(DeleteBehavior.Restrict);
            }

            foreignKeys.Single(fk => fk.Properties[0].Name == nameof(InAppNotification.EmployeeId))
                       .IsRequired.ShouldBeTrue();
            foreignKeys.Single(fk => fk.Properties[0].Name == nameof(InAppNotification.ActorEmployeeId))
                       .IsRequired.ShouldBeFalse();

            var constraints = await db.Database.SqlQuery<string>(
                                  $"""
                                   SELECT conname::text AS "Value"
                                   FROM pg_constraint
                                   WHERE conrelid = '"InAppNotifications"'::regclass AND contype = 'f'
                                   ORDER BY conname
                                   """).ToArrayAsync(TestContext.Current.CancellationToken);

            constraints.ShouldBe(
            [
                "FK_InAppNotifications_Employees_ActorEmployeeId_OrganizationId",
                "FK_InAppNotifications_Employees_EmployeeId_OrganizationId"
            ]);
        });
    }

    [Fact]
    public async Task DetailAndListKeepDeletedActorNameAndOmitDeletedAvatar()
    {
        using var actorClient = await CreateApproverClientAsync();
        var actorId = DefaultApproverId;
        var notificationId = await SeedAsync();
        var metadata = JsonSerializer.Serialize(new { context = new string('x', 512) });
        var now = App.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        var name = await ExecuteDbContextAsync(async db =>
        {
            db.Model.FindEntityType(typeof(InAppNotification))!
              .FindProperty(nameof(InAppNotification.MetadataJson))!.GetMaxLength().ShouldBeNull();

            db.ProfileImages.Add(
                new()
                {
                    EmployeeId = actorId, Type = ImageType.Employee, ObjectKey = "public/employees/old-avatar.jpg",
                    DeletedAt = now
                });
            await db.SaveChangesAsync();
            var actorName = await db.Employees.Where(e => e.Id == actorId)
                                    .Select(e => e.User.FirstName + " " + e.User.LastName).SingleAsync();
            await db.InAppNotifications.Where(n => n.Id == notificationId).ExecuteUpdateAsync(setters => setters
                .SetProperty(n => n.ActorEmployeeId, actorId).SetProperty(n => n.MetadataJson, metadata));
            await db.Employees.Where(e => e.Id == actorId)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(e => e.DeletedAt, now));

            return actorName.Trim();
        });

        using var client = CreateClient();
        var detail = (await client.GetFromJsonAsync<InAppNotificationResponse>(Route + "/" + notificationId, Json))!;
        var list = (await client.GetFromJsonAsync<InboxListResponse>(Route, Json))!;

        foreach (var item in new[] { detail, list.Data.Single() })
        {
            item.ActorEmployeeId.ShouldBe(actorId);
            item.ActorName.ShouldBe(name);
            item.ActorProfileImageUrl.ShouldBeNull();
            using var shape = JsonDocument.Parse(item.MetadataJson!);
            shape.RootElement.GetProperty("context").GetString().ShouldBe(new('x', 512));
        }
    }

    [Fact]
    public async Task ListAndBatchUseOneClockReadingForVisibilityAndUpdates()
    {
        var id = await SeedAsync();
        var ct = TestContext.Current.CancellationToken;
        var time = new DateTimeOffset(2026, 11, 27, 10, 0, 0, TimeSpan.Zero);
        var clock = new Mock<TimeProvider>();
        clock.Setup(provider => provider.GetUtcNow()).Returns(time);

        await ExecuteDbContextAsync(async db =>
        {
            await db.InAppNotifications.Where(n => n.Id == id)
                    .ExecuteUpdateAsync(s => s.SetProperty(n => n.ExpiresAt, time.UtcDateTime.AddSeconds(1)), ct);

            var user = Mock.Of<ICurrentUserService>(u =>
                u.OrganizationId == DefaultOrganizationId && u.EmployeeId == DefaultEmployeeId);
            var inbox = new InboxService(
                db,
                user,
                clock.Object,
                App.Services.GetRequiredService<IStorageService>(),
                App.Services.GetRequiredService<InboxRealtime>());

            var list = await inbox.ListAsync(new(), ct);
            list.Data.Single().Id.ShouldBe(id);
            list.UnreadCount.ShouldBe(1);
            list.UnseenCount.ShouldBe(1);
            clock.Verify(provider => provider.GetUtcNow(), Times.Once);
            clock.Invocations.Clear();

            var result = await inbox.BatchReadAsync(new([new(id, true)]), ct);
            result.Successful.Single().Id.ShouldBe(id);
            var stored = await db.InAppNotifications.AsNoTracking().SingleAsync(n => n.Id == id, ct);
            stored.ReadAt.ShouldBe(time.UtcDateTime);
            stored.SeenAt.ShouldBe(time.UtcDateTime);
            clock.Verify(provider => provider.GetUtcNow(), Times.Once);
        });
    }

    [Fact]
    public async Task SeenClearsBadgeWithoutReadingAndReadAllRespectsCutoff()
    {
        var older = await SeedAsync();
        using var readClient = CreateClient();
        var initial = (await readClient.GetFromJsonAsync<InboxSummary>(Route + "/summary", Json))!;
        initial.UnseenCount.ShouldBe(1);
        initial.UnreadByCategory[NotificationCategory.Leave].ShouldBe(1);
        var cutoff = initial.LatestCreatedAt!.Value;
        var newer = await SeedAsync(cutoff.AddMinutes(1));

        using var seenClient = CreateIdempotentClient();
        var seen = await seenClient.PostAsJsonAsync(Route + "/seen", new InboxSeenRequest(cutoff));
        seen.StatusCode.ShouldBe(HttpStatusCode.OK);
        var result = (await seen.Content.ReadFromJsonAsync<InboxBulkResponse>())!;
        result.UpdatedCount.ShouldBe(1);
        result.UnreadCount.ShouldBe(2);
        result.UnseenCount.ShouldBe(1);

        using var markClient = CreateIdempotentClient();
        var read =
            await markClient.PostAsJsonAsync(Route + "/read-all", new InboxBulkRequest(cutoff, null, null, null));
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        var rows = await ExecuteDbContextAsync(db => db.InAppNotifications.ToDictionaryAsync(n => n.Id));
        rows[older].ReadAt.ShouldNotBeNull();
        rows[newer].ReadAt.ShouldBeNull();
        rows[newer].SeenAt.ShouldBeNull();
    }

    [Fact]
    public async Task CursorKeepsOlderPageStableAndBatchReturnsItemFailures()
    {
        var first = await SeedAsync();
        var second = await SeedAsync();
        using var readClient = CreateClient();
        var page = (await readClient.GetFromJsonAsync<InboxListResponse>(Route + "?pageSize=1", Json))!;
        page.Data.Length.ShouldBe(1);
        page.OlderCursor.ShouldNotBeNullOrWhiteSpace();
        var newest = await SeedAsync();
        var older = (await readClient.GetFromJsonAsync<InboxListResponse>(
                         Route + "?pageSize=1&before=" + page.OlderCursor,
                         Json))!;
        older.Data.Select(item => item.Id).ShouldBe(new[] { first, second }.Except(page.Data.Select(n => n.Id)));
        older.Data.ShouldNotContain(item => item.Id == newest);
        var filter = Uri.EscapeDataString("category=Leave,isRead=false");
        var filtered = (await readClient.GetFromJsonAsync<InboxListResponse>(Route + "?filter=" + filter, Json))!;
        filtered.Count.ShouldBe(3);
        filtered.Data.ShouldAllBe(item => item.Category == NotificationCategory.Leave && !item.IsRead);

        using var batchClient = CreateIdempotentClient();
        var response = await batchClient.PostAsJsonAsync(
                           Route + "/batch/read",
                           new InboxBatchReadRequest([new(first, true), new(Guid.NewGuid(), true), new(first, false)]));
        ((int)response.StatusCode).ShouldBe(207);
        var batch = (await response.Content.ReadFromJsonAsync<BatchOperationResponse>())!;
        batch.Successful.Single().Id.ShouldBe(first);
        batch.Failed.Select(item => item.Status).ShouldBe([404, 400]);
    }

    [Fact]
    public async Task DetailAndReadAreSelfScopedAndArchiveRequiresCurrentETag()
    {
        var id = await SeedAsync();
        using var outsider =
            CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-EmployeeId", Guid.NewGuid().ToString()));
        (await outsider.GetAsync(Route + "/" + id)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        using var reader = CreateClient();
        var response = await reader.GetAsync(Route + "/" + id);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var initialTag = response.Headers.ETag!.Tag;
        var detail = (await response.Content.ReadFromJsonAsync<InAppNotificationResponse>(Json))!;
        initialTag.ShouldBe(ConcurrencyTokenHelper.ToHeader(detail.ConcurrencyToken));

        using var read = CreateIdempotentClient();
        var update = await read.PostAsync(Route + "/" + id + "/read", null);
        update.StatusCode.ShouldBe(HttpStatusCode.OK);
        var item = (await update.Content.ReadFromJsonAsync<InAppNotificationResponse>(Json))!;
        item.ReadAt.ShouldNotBeNull();

        using var stale = CreateIdempotentClient(initialTag);
        (await stale.DeleteAsync(Route + "/" + id)).StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        using var archive = CreateIdempotentClient(item.ConcurrencyToken);
        (await archive.DeleteAsync(Route + "/" + id)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var page = (await reader.GetFromJsonAsync<InboxListResponse>(Route, Json))!;
        page.Data.ShouldBeEmpty();
    }

    [Fact]
    public async Task StreamSendsSnapshotAndSynchronizesTwoTabs()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        var ct = timeout.Token;
        using var client = CreateClient();
        using var first = await client.GetAsync(Route + "/stream", HttpCompletionOption.ResponseHeadersRead, ct);
        using var second = await client.GetAsync(
                               Route + "/stream?since=previous",
                               HttpCompletionOption.ResponseHeadersRead,
                               ct);
        first.Content.Headers.ContentType!.MediaType.ShouldBe("text/event-stream");
        using var firstTab = new StreamReader(await first.Content.ReadAsStreamAsync(ct));
        using var secondTab = new StreamReader(await second.Content.ReadAsStreamAsync(ct));
        (await ReadEventAsync(firstTab, ct)).ShouldBe("snapshot");
        (await ReadEventAsync(secondTab, ct)).ShouldBe("snapshot");

        using var scope = App.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<AppDbContext>().CurrentOrganizationId = DefaultOrganizationId;
        var notification = new InAppNotification
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Title = "New notice",
            Body = "Notice body"
        };
        await scope.ServiceProvider.GetRequiredService<IInAppNotificationService>().WriteAsync([notification], ct);
        (await ReadEventAsync(firstTab, ct)).ShouldBe("notification.created");
        (await ReadEventAsync(secondTab, ct)).ShouldBe("notification.created");

        var clock = App.Services.GetRequiredService<TimeProvider>();
        using var request = new HttpRequestMessage(HttpMethod.Get, Route + "/stream");
        request.Headers.Add("Last-Event-ID", Guid.CreateVersion7(clock.GetUtcNow().AddMinutes(-1)).ToString());
        using var resumed = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        using var resumedTab = new StreamReader(await resumed.Content.ReadAsStreamAsync(ct));
        (await ReadEventAsync(resumedTab, ct)).ShouldBe("snapshot");
        (await ReadEventAsync(resumedTab, ct)).ShouldBe("inbox.synced");
        string? line;
        do
            line = await resumedTab.ReadLineAsync(ct);
        while (line != null && !line.StartsWith("data:", StringComparison.Ordinal));
        line.ShouldNotBeNull();
        line.ShouldContain(notification.Id.ToString());

        using var read = CreateIdempotentClient();
        (await read.PostAsync(Route + "/" + notification.Id + "/read", null, ct)).StatusCode
            .ShouldBe(HttpStatusCode.OK);
        (await ReadEventAsync(firstTab, ct)).ShouldBe("notification.updated");
        (await ReadEventAsync(secondTab, ct)).ShouldBe("notification.updated");
    }

    [Fact]
    public async Task StreamRetriesFailedSubscriptionThenSendsIdFreePings()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        var ct = timeout.Token;
        var now = new DateTimeOffset(2026, 8, 15, 12, 0, 0, TimeSpan.Zero).AddTicks(1234560);
        var overlapping = await SeedAsync(now.UtcDateTime.AddSeconds(-2));
        var beforeOverlap = await SeedAsync(now.UtcDateTime.AddSeconds(-6));
        var tick = new TaskCompletionSource<Action>(TaskCreationOptions.RunContinuationsAsynchronously);
        var timer = new Mock<TimeProvider>();
        timer.Setup(t => t.GetUtcNow()).Returns(now);
        timer.Setup(t => t.CreateTimer(
                 It.IsAny<TimerCallback>(),
                 It.IsAny<object?>(),
                 It.IsAny<TimeSpan>(),
                 It.IsAny<TimeSpan>()))
             .Returns((TimerCallback callback, object? state, TimeSpan _, TimeSpan _) =>
             {
                 tick.TrySetResult(() => callback(state));

                 return Mock.Of<ITimer>();
             });

        var channel = InboxRealtime.Channel(DefaultOrganizationId, DefaultEmployeeId);
        SeyalAppFixture.FailNextInboxSubscription[channel] = 0;
        SeyalAppFixture.TimeProviderDictionary[TestExecutionId] = timer.Object;

        try
        {
            using var client = CreateClient();
            using var response = await client.GetAsync(
                                     Route + "/stream?since=" + Uri.EscapeDataString($"{now:O}"),
                                     HttpCompletionOption.ResponseHeadersRead,
                                     ct);
            using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(ct));
            var snapshot = await ReadFrameAsync(reader, ct);
            snapshot.ShouldContain("event: snapshot");
            snapshot.ShouldContain($"id: {now:O}");
            var catchUp = await ReadFrameAsync(reader, ct);
            catchUp.ShouldContain("event: inbox.synced");
            catchUp.ShouldContain(overlapping.ToString());
            catchUp.ShouldNotContain(beforeOverlap.ToString());

            var advance = await tick.Task.WaitAsync(ct);
            advance();
            (await ReadFrameAsync(reader, ct)).ShouldContain("event: snapshot");

            await App.Services.GetRequiredService<InboxRealtime>().PublishAsync(
                DefaultOrganizationId,
                DefaultEmployeeId,
                "notification.updated",
                Guid.NewGuid());
            (await ReadFrameAsync(reader, ct)).ShouldContain("event: notification.updated");

            advance();
            var ping = await ReadFrameAsync(reader, ct);
            ping.ShouldContain("event: ping");
            ping.ShouldNotContain("id:");
            ping.ShouldNotContain("unreadCount");
        }
        finally
        {
            await timeout.CancelAsync();
            SeyalAppFixture.TimeProviderDictionary.TryRemove(TestExecutionId, out _);
            SeyalAppFixture.FailNextInboxSubscription.TryRemove(channel, out _);
        }
    }

    private static async Task<string> ReadFrameAsync(StreamReader reader, CancellationToken ct)
    {
        var lines = new List<string>();

        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (line.Length == 0)
                return string.Join("\n", lines);

            lines.Add(line);
        }

        throw new EndOfStreamException("The inbox stream ended before the next frame.");
    }

    private static async Task<string> ReadEventAsync(StreamReader reader, CancellationToken ct)
    {
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (line.StartsWith("event:", StringComparison.Ordinal))
                return line["event:".Length..].Trim();
        }

        throw new EndOfStreamException("The inbox stream ended before the next event.");
    }

    [Fact]
    public async Task RetentionPurgesArchivedReadExpiredAndOldUnreadRows()
    {
        var clock = App.Services.GetRequiredService<TimeProvider>();
        var now = clock.GetUtcNow().UtcDateTime;
        var archived = await SeedAsync(now.AddDays(-60));
        var read = await SeedAsync(now.AddDays(-120));
        var expired = await SeedAsync(now.AddDays(-15));
        var unread = await SeedAsync(now.AddDays(-181));
        var recent = await SeedAsync(now.AddDays(-179));

        await ExecuteDbContextAsync(async db =>
        {
            await db.InAppNotifications.Where(n => n.Id == archived)
                    .ExecuteUpdateAsync(s => s.SetProperty(n => n.ArchivedAt, now.AddDays(-31)));
            await db.InAppNotifications.Where(n => n.Id == read)
                    .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now.AddDays(-91)));
            await db.InAppNotifications.Where(n => n.Id == expired)
                    .ExecuteUpdateAsync(s => s.SetProperty(n => n.ExpiresAt, now.AddDays(-8)));

            await new InAppNotificationRetentionJob(App.Services.GetRequiredService<IServiceScopeFactory>(), clock)
                .Execute(
                    Mock.Of<IJobExecutionContext>(),
                    TestContext.Current.CancellationToken);
            (await db.InAppNotifications.Select(n => n.Id).ToArrayAsync()).ShouldBe([recent]);
        });
    }

    [Fact]
    public async Task ReplayedBranchEventDeduplicatesButAnotherOccurrenceCreatesItsOwnNotification()
    {
        const NotificationEventType type = NotificationEventType.ManualPunchDeleted;
        await ExecuteDbContextAsync(async db =>
        {
            var employee = await db.Employees.SingleAsync(e => e.Id == DefaultEmployeeId);
            employee.NotificationPreferences = new()
            {
                Preferences = new() { [type.ToString()] = new() { Email = false, PushApi = false } }
            };
            await db.SaveChangesAsync();
        });
        var handler = new ManualPunchDeletedHandler(
            App.Services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<BaseNotificationHandler<ManualPunchDeletedEvent>>.Instance);

        ManualPunchDeletedEvent Occurrence()
            => new()
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, EmployeeId = DefaultEmployeeId,
                Date = new(2026, 3, 1)
            };

        var original = Occurrence();
        var replay = JsonSerializer.Deserialize<ManualPunchDeletedEvent>(JsonSerializer.Serialize(original))!;
        var later = Occurrence();
        var ct = TestContext.Current.CancellationToken;
        await handler.HandleAsync(original, ct);
        await handler.HandleAsync(replay, ct);
        await handler.HandleAsync(later, ct);

        var rows = await ExecuteDbContextAsync(db
                       => db.InAppNotifications.Where(n => n.EventType == type).ToArrayAsync());
        rows.Length.ShouldBe(2);
        rows.Select(n => n.DeduplicationKey).ShouldBe(
            [$"event:{original.DeliveryId}", $"event:{later.DeliveryId}"],
            true);
    }

    private async Task<Guid> SeedAsync(DateTime? createdAt = null)
    {
        var row = new InAppNotification
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
            EventType = NotificationEventType.LeaveApproved, Category = NotificationCategory.Leave,
            Title = "Leave approved", Body = "Your request was approved."
        };
        await ExecuteDbContextAsync(async db =>
        {
            db.InAppNotifications.Add(row);
            await db.SaveChangesAsync();

            if (createdAt.HasValue)
            {
                await db.InAppNotifications.Where(n => n.Id == row.Id)
                        .ExecuteUpdateAsync(s => s.SetProperty(n => n.CreatedAt, createdAt.Value));
            }
        });

        return row.Id;
    }
}