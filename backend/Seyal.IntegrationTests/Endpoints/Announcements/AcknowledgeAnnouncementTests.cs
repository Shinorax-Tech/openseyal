using System.Net;
using FastEndpoints;
using Seyal.Features.Announcements;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Announcements;

public class AcknowledgeAnnouncementTests(SeyalAppFixture app) : AnnouncementTestBase(app)
{
    [Fact]
    public async Task AcknowledgeAnnouncement_FirstAction_SetsReadAndAcknowledgedTogether()
    {
        var a = await PublishAsync(await CreateAsync(Input(true)));
        var (http, receipt) = await CreateIdempotentClient(a.ConcurrencyToken)
                                  .POSTAsync<AcknowledgeAnnouncementEndpoint, AnnouncementActionRequest,
                                      AnnouncementReceiptResponse>(new() { Id = a.Id });
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        receipt.AcknowledgedAt.ShouldBe(Now);
        receipt.ReadAt.ShouldBe(receipt.AcknowledgedAt);
        var (_, repeat) = await CreateIdempotentClient(receipt.ConcurrencyToken)
                              .POSTAsync<AcknowledgeAnnouncementEndpoint, AnnouncementActionRequest,
                                  AnnouncementReceiptResponse>(new() { Id = a.Id });
        repeat.ShouldBe(receipt);
    }

    [Fact]
    public async Task AcknowledgeAnnouncement_NotRequired_Returns409()
    {
        var a = await PublishAsync(await CreateAsync());
        var (http, _) = await CreateIdempotentClient(a.ConcurrencyToken)
                            .POSTAsync<AcknowledgeAnnouncementEndpoint, AnnouncementActionRequest,
                                AnnouncementReceiptResponse>(new() { Id = a.Id });
        http.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task AcknowledgeAnnouncement_StaleReceipt_Returns412()
    {
        var a = await PublishAsync(await CreateAsync(Input(true)));
        var (_, receipt) = await CreateIdempotentClient(a.ConcurrencyToken)
                               .POSTAsync<MarkAnnouncementReadEndpoint, AnnouncementActionRequest,
                                   AnnouncementReceiptResponse>(new() { Id = a.Id });
        var (http, _) = await CreateIdempotentClient("1")
                            .POSTAsync<AcknowledgeAnnouncementEndpoint, AnnouncementActionRequest,
                                AnnouncementReceiptResponse>(new() { Id = a.Id });
        http.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }
}