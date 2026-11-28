using System.Net;
using FastEndpoints;
using Seyal.Features.Announcements;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Announcements;

public class UpdateAnnouncementTests(SeyalAppFixture app) : AnnouncementTestBase(app)
{
    [Fact]
    public async Task UpdateAnnouncement_DesignationTargets_AdvanceTokenAndFreezeAfterPublication()
    {
        var designation = await DesignationAsync(await DepartmentAsync());
        var a = await CreateAsync();
        var req = new UpdateAnnouncementRequest
        {
            Id = a.Id, Title = a.Title, Content = a.Content, AudienceGroups = [new() { DesignationIds = [designation] }]
        };
        var (http, edited) = await CreateIdempotentClient(a.ConcurrencyToken)
                                 .PATCHAsync<UpdateAnnouncementEndpoint, UpdateAnnouncementRequest,
                                     AnnouncementResponse>(req);
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        edited.AudienceGroups[0].DesignationTargets.Select(t => t.Id).ShouldBe([designation]);
        edited.ConcurrencyToken.ShouldNotBe(a.ConcurrencyToken);
        var published = await PublishAsync(edited);
        Group(req).DesignationIds = [];
        req.TargetAllEmployees = true;
        req.AudienceGroups = [];
        var (denied, _) = await CreateIdempotentClient(published.ConcurrencyToken)
                              .PATCHAsync<UpdateAnnouncementEndpoint, UpdateAnnouncementRequest, AnnouncementResponse>(
                                  req);
        denied.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task UpdateAnnouncement_PublishedContent_PreservesAcknowledgmentAndRejectsAudienceChanges()
    {
        var a = await PublishAsync(await CreateAsync(Input(true)));
        var (_, receipt) = await CreateIdempotentClient(a.ConcurrencyToken)
                               .POSTAsync<AcknowledgeAnnouncementEndpoint, AnnouncementActionRequest,
                                   AnnouncementReceiptResponse>(new() { Id = a.Id });
        var update = new UpdateAnnouncementRequest
        {
            Id = a.Id, Title = "Correction", Content = "Updated Markdown", TargetAllEmployees = true,
            RequiresAcknowledgment = true
        };
        var (http, edited) = await CreateIdempotentClient(a.ConcurrencyToken)
                                 .PATCHAsync<UpdateAnnouncementEndpoint, UpdateAnnouncementRequest,
                                     AnnouncementResponse>(update);
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        edited.AcknowledgedAt.ShouldBe(receipt.AcknowledgedAt);
        edited.Content.ShouldBe(update.Content);
        edited.ConcurrencyToken.ShouldNotBe(a.ConcurrencyToken);
        update.TargetAllEmployees = false;
        Group(update).BranchIds = [DefaultBranchId];
        var (denied, _) = await CreateIdempotentClient(edited.ConcurrencyToken)
                              .PATCHAsync<UpdateAnnouncementEndpoint, UpdateAnnouncementRequest, AnnouncementResponse>(
                                  update);
        denied.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var (stale, _) = await CreateIdempotentClient(a.ConcurrencyToken)
                             .PATCHAsync<UpdateAnnouncementEndpoint, UpdateAnnouncementRequest, AnnouncementResponse>(
                                 update);
        stale.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task UpdateAnnouncement_TargetOnlyChange_AdvancesParentToken()
    {
        var a = await CreateAsync();
        var (http, edited) = await CreateIdempotentClient(a.ConcurrencyToken)
                                 .PATCHAsync<UpdateAnnouncementEndpoint, UpdateAnnouncementRequest,
                                     AnnouncementResponse>(
                                     new()
                                     {
                                         Id = a.Id, Title = a.Title, Content = a.Content,
                                         AudienceGroups = [new() { BranchIds = [DefaultBranchId] }]
                                     });
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        edited.ConcurrencyToken.ShouldNotBe(a.ConcurrencyToken);
        edited.AudienceGroups[0].BranchTargets.Length.ShouldBe(1);
    }
}