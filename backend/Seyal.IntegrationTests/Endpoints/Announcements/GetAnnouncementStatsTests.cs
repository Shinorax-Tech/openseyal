using System.Net;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Seyal.Features.Announcements;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Announcements;

public class GetAnnouncementStatsTests(SeyalAppFixture app) : AnnouncementTestBase(app)
{
    [Fact]
    public async Task GetAnnouncementStats_DesignationAudience_CurrentRecipientsExcludeFormerAssignments()
    {
        var department = await DepartmentAsync();
        var designation = await DesignationAsync(department);
        var other = await EmployeeAsync(department: department, designation: designation);
        await EmployeeAsync(department: department);
        await ExecuteDbContextAsync(async db =>
        {
            var assignment = await db.EmployeeAssignments.SingleAsync(e => e.EmployeeId == DefaultEmployeeId);
            assignment.DepartmentId = department;
            assignment.DesignationId = designation;
            await db.SaveChangesAsync();
        });
        var input = Input(true);
        input.TargetAllEmployees = false;
        Group(input).DesignationIds = [designation];
        var a = await PublishAsync(await CreateAsync(input));
        var (ack, _) = await CreateIdempotentClient(a.ConcurrencyToken)
                           .POSTAsync<AcknowledgeAnnouncementEndpoint, AnnouncementActionRequest,
                               AnnouncementReceiptResponse>(new() { Id = a.Id });
        ack.StatusCode.ShouldBe(HttpStatusCode.OK);
        var (_, initial) = await CreateClient()
                               .GETAsync<GetAnnouncementStatsEndpoint, AnnouncementIdRequest,
                                   AnnouncementStatsResponse>(new() { Id = a.Id });
        initial.TotalTargeted.ShouldBe(2);
        initial.AcknowledgedCount.ShouldBe(1);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.EmployeeAssignments.SingleAsync(e => e.EmployeeId == DefaultEmployeeId)).DesignationId = null;
            await db.SaveChangesAsync();
        });
        var (_, after) = await CreateClient()
                             .GETAsync<GetAnnouncementStatsEndpoint, AnnouncementIdRequest, AnnouncementStatsResponse>(
                                 new() { Id = a.Id });
        after.TotalTargeted.ShouldBe(1);
        after.AcknowledgedCount.ShouldBe(0);
        var (_, recipients) = await CreateClient()
                                  .GETAsync<GetAnnouncementRecipientsEndpoint, GetAnnouncementRecipientsRequest,
                                      Paging<AnnouncementRecipientResponse>>(new() { Id = a.Id });
        recipients.Data.Select(r => r.EmployeeId).ShouldBe([other]);
        await ExecuteDbContextAsync(async db
            => (await db.AnnouncementReceipts.AsNoTracking().CountAsync()).ShouldBe(1));
    }

    [Fact]
    public async Task GetAnnouncementStats_CurrentAudienceAndPendingList_UseSameDenominator()
    {
        var other = await EmployeeAsync();
        var a = await PublishAsync(await CreateAsync(Input(true)));
        await CreateIdempotentClient(a.ConcurrencyToken)
            .POSTAsync<AcknowledgeAnnouncementEndpoint, AnnouncementActionRequest, AnnouncementReceiptResponse>(
                new() { Id = a.Id });
        var (http, stats) = await CreateClient()
                                .GETAsync<GetAnnouncementStatsEndpoint, AnnouncementIdRequest,
                                    AnnouncementStatsResponse>(new() { Id = a.Id });
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        stats.TotalTargeted.ShouldBe(2);
        stats.ReadCount.ShouldBe(1);
        stats.AcknowledgedPercentage.ShouldBe(50m);
        var (_, pending) = await CreateClient()
                               .GETAsync<GetAnnouncementRecipientsEndpoint, GetAnnouncementRecipientsRequest,
                                   Paging<AnnouncementRecipientResponse>>(
                                   new() { Id = a.Id, Filter = "IsAcknowledged=false" });
        pending.Count.ShouldBe(1);
        pending.Data.Select(r => r.EmployeeId).ShouldBe([other]);
    }

    [Fact]
    public async Task GetAnnouncementStats_TransferredRecipient_ExcludesOldReceipt()
    {
        var branch = await BranchAsync();
        var input = Input(true);
        input.TargetAllEmployees = false;
        Group(input).BranchIds = [DefaultBranchId];
        var a = await PublishAsync(await CreateAsync(input));
        await CreateIdempotentClient(a.ConcurrencyToken)
            .POSTAsync<AcknowledgeAnnouncementEndpoint, AnnouncementActionRequest, AnnouncementReceiptResponse>(
                new() { Id = a.Id });
        await ExecuteDbContextAsync(async db =>
        {
            (await db.EmployeeAssignments.SingleAsync(e => e.EmployeeId == DefaultEmployeeId)).BranchId = branch;
            await db.SaveChangesAsync();
        });
        var (_, stats) = await CreateClient()
                             .GETAsync<GetAnnouncementStatsEndpoint, AnnouncementIdRequest, AnnouncementStatsResponse>(
                                 new() { Id = a.Id });
        stats.TotalTargeted.ShouldBe(0);
        stats.ReadCount.ShouldBe(0);
        stats.AcknowledgedPercentage.ShouldBe(0);
        await ExecuteDbContextAsync(async db => (await db.AnnouncementReceipts.CountAsync()).ShouldBe(1));
    }

    [Fact]
    public async Task GetAnnouncementStats_NonauthorScopedManager_Returns404()
    {
        var author = await EmployeeAsync();
        var a = await SeedAsync(author: author, all: false, branches: [DefaultBranchId]);
        var (http, _) = await Scoped(new(false, new HashSet<Guid> { DefaultBranchId }))
                            .GETAsync<GetAnnouncementStatsEndpoint, AnnouncementIdRequest, AnnouncementStatsResponse>(
                                new() { Id = a.Id });
        http.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}