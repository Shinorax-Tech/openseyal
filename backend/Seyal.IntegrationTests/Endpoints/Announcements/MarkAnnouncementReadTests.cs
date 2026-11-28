using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Features.Announcements;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Announcements;

public class MarkAnnouncementReadTests(SeyalAppFixture app) : AnnouncementTestBase(app)
{
    [Fact]
    public async Task MarkAnnouncementRead_RepeatedAction_PreservesTimestampAndReceiptToken()
    {
        var a = await PublishAsync(await CreateAsync());
        var (http, receipt) = await CreateIdempotentClient(a.ConcurrencyToken)
                                  .POSTAsync<MarkAnnouncementReadEndpoint, AnnouncementActionRequest,
                                      AnnouncementReceiptResponse>(new() { Id = a.Id });
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        receipt.ReadAt.ShouldBe(Now);
        receipt.AcknowledgedAt.ShouldBeNull();
        var (_, repeat) = await CreateIdempotentClient(receipt.ConcurrencyToken)
                              .POSTAsync<MarkAnnouncementReadEndpoint, AnnouncementActionRequest,
                                  AnnouncementReceiptResponse>(new() { Id = a.Id });
        repeat.ReadAt.ShouldBe(receipt.ReadAt);
        repeat.ConcurrencyToken.ShouldBe(receipt.ConcurrencyToken);
        var (_, detail) = await CreateClient()
                              .GETAsync<GetAnnouncementFeedItemEndpoint, AnnouncementIdRequest, AnnouncementResponse>(
                                  new() { Id = a.Id });
        detail.IsRead.ShouldBeTrue();
        detail.ReceiptConcurrencyToken.ShouldBe(receipt.ConcurrencyToken);
        await ExecuteDbContextAsync(async db => (await db.AnnouncementReceipts.CountAsync()).ShouldBe(1));
    }

    [Fact]
    public async Task MarkAnnouncementRead_ConcurrentFirstCreation_ExactlyOneSucceeds()
    {
        var a = await PublishAsync(await CreateAsync());
        var calls = Enumerable.Range(0, 2).Select(_ => CreateIdempotentClient(a.ConcurrencyToken)
            .POSTAsync<MarkAnnouncementReadEndpoint, AnnouncementActionRequest, AnnouncementReceiptResponse>(
                new() { Id = a.Id }));
        var results = await Task.WhenAll(calls);
        results.Select(r => r.Response.StatusCode).Order()
               .ShouldBe(new[] { HttpStatusCode.OK, HttpStatusCode.PreconditionFailed }.Order());
        await ExecuteDbContextAsync(async db => (await db.AnnouncementReceipts.CountAsync()).ShouldBe(1));
    }

    [Fact]
    public async Task MarkAnnouncementRead_HiddenAnnouncement_Returns404()
    {
        var a = await SeedAsync(all: false, branches: [await BranchAsync()]);
        var (http, _) = await CreateIdempotentClient(a.xmin.ToString())
                            .POSTAsync<MarkAnnouncementReadEndpoint, AnnouncementActionRequest,
                                AnnouncementReceiptResponse>(new() { Id = a.Id });
        http.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}