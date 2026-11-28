using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Seyal.Domain.Entities.Announcements;
using Seyal.Domain.Enums;
using Seyal.Features.Announcements;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Announcements;

public class PublishAnnouncementTests(SeyalAppFixture app) : AnnouncementTestBase(app)
{
    [Fact]
    public async Task PublishAnnouncement_ScheduledDesignationAudience_PreservesTargets()
    {
        var designation = await DesignationAsync(await DepartmentAsync());
        var a = await SeedAsync(AnnouncementStatus.Scheduled, all: false, designations: [designation]);
        var job = new AnnouncementPublicationJob(
            App.Services.GetRequiredService<IServiceScopeFactory>(),
            App.Services.GetRequiredService<TimeProvider>(),
            Mock.Of<ILogger<AnnouncementPublicationJob>>());
        await job.ActivateAsync(DefaultOrganizationId, a.Id, TestContext.Current.CancellationToken);
        var (http, detail) = await CreateClient()
                                 .GETAsync<GetAnnouncementEndpoint, AnnouncementIdRequest, AnnouncementResponse>(
                                     new() { Id = a.Id });
        http.StatusCode.ShouldBe(HttpStatusCode.OK);
        detail.Status.ShouldBe(AnnouncementStatus.Published);
        detail.AudienceGroups[0].DesignationTargets.Select(t => t.Id).ShouldBe([designation]);
    }

    [Fact]
    public async Task PublishAnnouncement_ImmediateAndScheduled_ExposeCorrectStatusAndTimes()
    {
        var a = await PublishAsync(await CreateAsync());
        a.Status.ShouldBe(AnnouncementStatus.Published);
        a.PublishedAt.ShouldBe(Now);
        var scheduled = await PublishAsync(await CreateAsync(), Now.AddHours(1));
        scheduled.Status.ShouldBe(AnnouncementStatus.Scheduled);
        scheduled.PublishedAt.ShouldBeNull();
        scheduled.ScheduledFor.ShouldBe(Now.AddHours(1));
        var (http, _) = await CreateIdempotentClient(a.ConcurrencyToken)
                            .POSTAsync<PublishAnnouncementEndpoint, PublishAnnouncementRequest, AnnouncementResponse>(
                                new() { Id = a.Id });
        http.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task PublishAnnouncement_ConcurrentActivation_PublishesOnce()
    {
        var a = await SeedAsync(AnnouncementStatus.Scheduled);
        var job = new AnnouncementPublicationJob(
            App.Services.GetRequiredService<IServiceScopeFactory>(),
            App.Services.GetRequiredService<TimeProvider>(),
            Mock.Of<ILogger<AnnouncementPublicationJob>>());
        await Task.WhenAll(
            job.ActivateAsync(DefaultOrganizationId, a.Id, default),
            job.ActivateAsync(DefaultOrganizationId, a.Id, default));
        var published = await FindEntityAsync<Announcement>(a.Id);
        published!.Status.ShouldBe(AnnouncementStatus.Published);
        published.PublishedAt.ShouldBe(Now);
        published.ScheduledFor.ShouldBeNull();
    }

    [Fact]
    public async Task PublishAnnouncement_RevokedAuthorAuthority_ReturnsScheduleToDraft()
    {
        var a = await SeedAsync(AnnouncementStatus.Scheduled);
        await ExecuteDbContextAsync(async db =>
        {
            db.UserRoles.RemoveRange(await db.UserRoles.Where(r => r.UserId == DefaultUserId).ToArrayAsync());
            await db.SaveChangesAsync();
        });
        var job = new AnnouncementPublicationJob(
            App.Services.GetRequiredService<IServiceScopeFactory>(),
            App.Services.GetRequiredService<TimeProvider>(),
            Mock.Of<ILogger<AnnouncementPublicationJob>>());
        await job.ActivateAsync(DefaultOrganizationId, a.Id, default);
        var draft = await FindEntityAsync<Announcement>(a.Id);
        draft!.Status.ShouldBe(AnnouncementStatus.Draft);
        draft.PublicationFailure.ShouldBe(AnnouncementPublicationFailure.AuthorityRevoked);
        draft.PublishedAt.ShouldBeNull();
    }

    [Fact]
    public async Task PublishAnnouncement_ExpiredSchedule_ReturnsActionableFailure()
    {
        var a = await SeedAsync(AnnouncementStatus.Scheduled);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Announcements.SingleAsync(x => x.Id == a.Id)).ExpiresAt = Now.AddSeconds(-1);
            await db.SaveChangesAsync();
        });
        var job = new AnnouncementPublicationJob(
            App.Services.GetRequiredService<IServiceScopeFactory>(),
            App.Services.GetRequiredService<TimeProvider>(),
            Mock.Of<ILogger<AnnouncementPublicationJob>>());
        await job.ActivateAsync(DefaultOrganizationId, a.Id, default);
        (await FindEntityAsync<Announcement>(a.Id))!.PublicationFailure.ShouldBe(
            AnnouncementPublicationFailure.Expired);
    }

    [Fact]
    public async Task PublishAnnouncement_CanceledAttempt_RemainsScheduledAndCanRetry()
    {
        var a = await SeedAsync(AnnouncementStatus.Scheduled);
        var job = new AnnouncementPublicationJob(
            App.Services.GetRequiredService<IServiceScopeFactory>(),
            App.Services.GetRequiredService<TimeProvider>(),
            Mock.Of<ILogger<AnnouncementPublicationJob>>());
        await Should.ThrowAsync<OperationCanceledException>(() => job.ActivateAsync(
            DefaultOrganizationId,
            a.Id,
            new(true)));
        (await FindEntityAsync<Announcement>(a.Id))!.Status.ShouldBe(AnnouncementStatus.Scheduled);
        await job.ActivateAsync(DefaultOrganizationId, a.Id, TestContext.Current.CancellationToken);
        (await FindEntityAsync<Announcement>(a.Id))!.Status.ShouldBe(AnnouncementStatus.Published);
    }
}