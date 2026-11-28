using System.Net;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Announcements;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Announcements;

public class GetAnnouncementFeedTests(SeyalAppFixture app) : AnnouncementTestBase(app)
{
    [Fact]
    public async Task GetAnnouncementFeed_DesignationIntersection_FollowsCurrentAssignment()
    {
        var department = await DepartmentAsync();
        var designation = await DesignationAsync(department);
        var selected = await SeedAsync(all: false, departments: [department], designations: [designation]);
        await SeedAsync(all: false, designations: [await DesignationAsync(department, "Engineer")]);
        var (_, before) = await CreateClient()
                              .GETAsync<GetAnnouncementFeedEndpoint, AnnouncementFeedQuery, AnnouncementFeedResponse>(
                                  new());
        before.Count.ShouldBe(0);
        await ExecuteDbContextAsync(async db =>
        {
            var assignment = await db.EmployeeAssignments.SingleAsync(e => e.EmployeeId == DefaultEmployeeId);
            assignment.DepartmentId = department;
            assignment.DesignationId = designation;
            await db.SaveChangesAsync();
        });
        var (_, after) = await CreateClient()
                             .GETAsync<GetAnnouncementFeedEndpoint, AnnouncementFeedQuery, AnnouncementFeedResponse>(
                                 new());
        after.Data.Select(a => a.Id).ShouldBe([selected.Id]);
        after.Data.Single().AudienceGroups[0].DesignationTargets.Single().Name.ShouldBe("Manager");
        await ExecuteDbContextAsync(async db =>
        {
            (await db.EmployeeAssignments.SingleAsync(e => e.EmployeeId == DefaultEmployeeId)).DesignationId = null;
            await db.SaveChangesAsync();
        });
        var (_, removed) = await CreateClient()
                               .GETAsync<GetAnnouncementFeedEndpoint, AnnouncementFeedQuery, AnnouncementFeedResponse>(
                                   new());
        removed.Count.ShouldBe(0);
    }

    [Fact]
    public async Task GetAnnouncementFeed_DeletedDesignationTarget_DoesNotBecomeWildcard()
    {
        var designation = await DesignationAsync(await DepartmentAsync());
        await SeedAsync(all: false, designations: [designation]);
        await ExecuteDbContextAsync(async db =>
        {
            db.Designations.Remove(await db.Designations.SingleAsync(d => d.Id == designation));
            await db.SaveChangesAsync();
        });
        var (_, feed) = await CreateClient()
                            .GETAsync<GetAnnouncementFeedEndpoint, AnnouncementFeedQuery, AnnouncementFeedResponse>(
                                new());
        feed.Count.ShouldBe(0);
    }

    [Fact]
    public async Task GetAnnouncementFeed_Empty_ReturnsNoContinuation()
    {
        var (http, response) = await CreateClient()
                                   .GETAsync<GetAnnouncementFeedEndpoint, AnnouncementFeedQuery,
                                       AnnouncementFeedResponse>(new());
        http.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Count.ShouldBe(0);
        response.Data.ShouldBeEmpty();
        response.HasMore.ShouldBeFalse();
        response.OlderCursor.ShouldBeNull();
    }

    [Fact]
    public async Task GetAnnouncementFeed_CursorTimeline_TiesNewPostsAndReceiptsRemainStable()
    {
        var announcements = new[]
            { await SeedAsync(), await SeedAsync(), await SeedAsync(), await SeedAsync(), await SeedAsync() };
        var ids = announcements.Select(a => a.Id).OrderBy(id => id).ToArray();
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Announcements.SingleAsync(a => a.Id == ids[0])).PinnedUntil = Now.AddDays(1);
            var acknowledged = await db.Announcements.SingleAsync(a => a.Id == ids[4]);
            acknowledged.RequiresAcknowledgment = true;
            db.AnnouncementReceipts.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, AnnouncementId = ids[4], EmployeeId = DefaultEmployeeId,
                    ReadAt = Now, AcknowledgedAt = Now
                });
            await db.SaveChangesAsync();
        });
        var client = CreateClient();
        var (http, latest) =
            await client.GETAsync<GetAnnouncementFeedEndpoint, AnnouncementFeedQuery, AnnouncementFeedResponse>(
                new() { PageSize = 2, OrderBy = "publishedAt asc,id asc" });
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        latest.Data.Select(a => a.Id).ShouldBe(ids[3..]);
        latest.HasMore.ShouldBeTrue();
        latest.Data.Last().IsAcknowledged.ShouldBeTrue();
        latest.Data.Last().IsRead.ShouldBeTrue();
        latest.Data.Last().ReceiptConcurrencyToken.ShouldNotBeNull();

        var fresh = await SeedAsync();
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Announcements.SingleAsync(a => a.Id == fresh.Id)).PublishedAt = Now;
            await db.SaveChangesAsync();
        });
        var (_, older) =
            await client.GETAsync<GetAnnouncementFeedEndpoint, AnnouncementFeedQuery, AnnouncementFeedResponse>(
                new() { PageSize = 2, Before = latest.OlderCursor });
        older.Data.Select(a => a.Id).ShouldBe(ids[1..3]);
        older.HasMore.ShouldBeTrue();
        var (_, oldest) =
            await client.GETAsync<GetAnnouncementFeedEndpoint, AnnouncementFeedQuery, AnnouncementFeedResponse>(
                new() { PageSize = 2, Before = older.OlderCursor });
        oldest.Data.Select(a => a.Id).ShouldBe(ids[..1]);
        oldest.Data.Single().IsPinned.ShouldBeTrue();
        oldest.HasMore.ShouldBeFalse();
        oldest.OlderCursor.ShouldBeNull();
    }

    [Fact]
    public async Task GetAnnouncementFeed_OrderBy_HonorsCallerSortWithoutPinning()
    {
        var early = await SeedAsync();
        var late = await SeedAsync();
        await ExecuteDbContextAsync(async db =>
        {
            var row = await db.Announcements.SingleAsync(a => a.Id == early.Id);
            row.PublishedAt = Now.AddHours(-2);
            row.PinnedUntil = Now.AddDays(1);
            await db.SaveChangesAsync();
        });
        var client = CreateClient();
        var (_, ascending) =
            await client.GETAsync<GetAnnouncementFeedEndpoint, AnnouncementFeedQuery, AnnouncementFeedResponse>(
                new() { OrderBy = "publishedAt asc,id asc" });
        ascending.Data.Select(a => a.Id).ShouldBe([early.Id, late.Id]);
        var (_, descending) =
            await client.GETAsync<GetAnnouncementFeedEndpoint, AnnouncementFeedQuery, AnnouncementFeedResponse>(
                new() { OrderBy = "publishedAt desc,id desc" });
        descending.Data.Select(a => a.Id).ShouldBe([late.Id, early.Id]);
    }

    [Theory, InlineData("invalid"), InlineData("e30")]
    public async Task GetAnnouncementFeed_InvalidCursor_Returns400(string cursor)
    {
        var (http, _) = await CreateClient()
                            .GETAsync<GetAnnouncementFeedEndpoint, AnnouncementFeedQuery, AnnouncementFeedResponse>(
                                new() { Before = cursor });
        http.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory, InlineData(false, false), InlineData(true, false), InlineData(true, true)]
    public async Task AuthorOrganizationIsIncludedAcrossResponses(bool assigned, bool hasDepartment)
    {
        Guid? departmentId = null;
        Guid? designationId = null;
        await ExecuteDbContextAsync(async db =>
        {
            var assignment = await db.EmployeeAssignments.SingleAsync(a => a.EmployeeId == DefaultEmployeeId);
            if (!assigned)
                assignment.CancelledAt = Now;

            if (hasDepartment)
            {
                var department = new Department
                {
                    OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Engineering"
                };
                var designation = new Designation
                {
                    OrganizationId = DefaultOrganizationId, DepartmentId = department.Id, Title = "Engineer"
                };
                db.Departments.Add(department);
                db.Designations.Add(designation);
                assignment.DepartmentId = departmentId = department.Id;
                assignment.DesignationId = designationId = designation.Id;
            }
            await db.SaveChangesAsync();
        });

        void AssertAuthor(AnnouncementResponse row)
        {
            row.AuthorBranchId.ShouldBe(assigned ? DefaultBranchId : null);
            row.AuthorBranchName.ShouldBe(assigned ? "Default HQ Branch" : null);
            row.AuthorDepartmentId.ShouldBe(departmentId);
            row.AuthorDepartmentName.ShouldBe(hasDepartment ? "Engineering" : null);
            row.AuthorDesignationId.ShouldBe(designationId);
            row.AuthorDesignationName.ShouldBe(hasDepartment ? "Engineer" : null);
        }

        var draft = await CreateAsync();
        AssertAuthor(draft);
        AssertAuthor(await PublishAsync(draft));
        var client = CreateClient();
        var (feedHttp, feed) = await client
                                   .GETAsync<GetAnnouncementFeedEndpoint, AnnouncementFeedQuery,
                                       AnnouncementFeedResponse>(new());
        feedHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        AssertAuthor(feed.Data.Single());
        var (detailHttp, detail) = await client
                                       .GETAsync<GetAnnouncementFeedItemEndpoint, AnnouncementIdRequest,
                                           AnnouncementResponse>(new() { Id = draft.Id });
        detailHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        AssertAuthor(detail);
        var (listHttp, list) = await client
                                   .GETAsync<GetAnnouncementsEndpoint, AnnouncementQuery, Paging<AnnouncementResponse>>(
                                       new());
        listHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        AssertAuthor(list.Data.Single());
        var (managedDetailHttp, managedDetail) = await client
                                                     .GETAsync<GetAnnouncementEndpoint, AnnouncementIdRequest,
                                                         AnnouncementResponse>(new() { Id = draft.Id });
        managedDetailHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        AssertAuthor(managedDetail);
    }

    [Theory, InlineData(false, false), InlineData(true, false), InlineData(true, true)]
    public async Task GetAnnouncementFeed_AuthorProfileImage_IncludedAcrossAnnouncementResponses(bool hasImage,
        bool deleted)
    {
        const string key = "public/employees/author.png";
        const string cdn = "https://images.test/";
        App.StorageServiceMock.SetupGet(s => s.PublicCdnPrefix).Returns(cdn);

        if (hasImage)
        {
            await ExecuteDbContextAsync(async db =>
            {
                var image = new ProfileImage
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    Type = ImageType.Employee, ObjectKey = key
                };
                db.ProfileImages.Add(image);
                await db.SaveChangesAsync();

                if (deleted)
                {
                    db.ProfileImages.Remove(image);
                    await db.SaveChangesAsync();
                }
            });
        }
        var expected = hasImage && !deleted ? cdn + key : null;
        var draft = await CreateAsync();
        draft.AuthorProfileImageUrl.ShouldBe(expected);
        var published = await PublishAsync(draft);
        published.AuthorProfileImageUrl.ShouldBe(expected);

        var client = CreateClient();
        var (feedHttp, feed) =
            await client.GETAsync<GetAnnouncementFeedEndpoint, AnnouncementFeedQuery, AnnouncementFeedResponse>(new());
        feedHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        feed.Count.ShouldBe(1);
        feed.Data.Single().AuthorProfileImageUrl.ShouldBe(expected);
        var (detailHttp, detail) =
            await client.GETAsync<GetAnnouncementFeedItemEndpoint, AnnouncementIdRequest, AnnouncementResponse>(
                new() { Id = draft.Id });
        detailHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        detail.AuthorProfileImageUrl.ShouldBe(expected);
        var (managedHttp, managed) =
            await client.GETAsync<GetAnnouncementsEndpoint, AnnouncementQuery, Paging<AnnouncementResponse>>(new());
        managedHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        managed.Data.Single().AuthorProfileImageUrl.ShouldBe(expected);
        var (managedDetailHttp, managedDetail) =
            await client.GETAsync<GetAnnouncementEndpoint, AnnouncementIdRequest, AnnouncementResponse>(
                new() { Id = draft.Id });
        managedDetailHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        managedDetail.AuthorProfileImageUrl.ShouldBe(expected);
    }

    [Fact]
    public async Task GetAnnouncementFeed_WindowsAndPagination_OnlyIncludesVisiblePublishedRows()
    {
        var visible = await SeedAsync();
        var pinned = await SeedAsync();
        var expired = await SeedAsync();
        var deleted = await SeedAsync();
        await SeedAsync(AnnouncementStatus.Draft);
        await SeedAsync(AnnouncementStatus.Scheduled);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Announcements.SingleAsync(a => a.Id == pinned.Id)).PinnedUntil = Now.AddDays(1);
            (await db.Announcements.SingleAsync(a => a.Id == pinned.Id)).PublishedAt = Now.AddMinutes(-30);
            (await db.Announcements.SingleAsync(a => a.Id == expired.Id)).ExpiresAt = Now.AddMinutes(-1);
            db.Announcements.Remove(await db.Announcements.SingleAsync(a => a.Id == deleted.Id));
            await db.SaveChangesAsync();
        });
        var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"));
        var (http, result) =
            await client.GETAsync<GetAnnouncementFeedEndpoint, AnnouncementFeedQuery, AnnouncementFeedResponse>(
                new() { PageSize = 1 });
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        result.Count.ShouldBe(2);
        result.Data.Select(a => a.Id).ShouldBe([pinned.Id]);
        result.HasMore.ShouldBeTrue();
        result.OlderCursor.ShouldNotBeNull();
        var (_, page) =
            await client.GETAsync<GetAnnouncementFeedEndpoint, AnnouncementFeedQuery, AnnouncementFeedResponse>(
                new() { PageSize = 1, Before = result.OlderCursor });
        page.Data.Select(a => a.Id).ShouldBe([visible.Id]);
        page.HasMore.ShouldBeFalse();
        page.OlderCursor.ShouldBeNull();
        await ExecuteDbContextAsync(async db => (await db.AnnouncementReceipts.CountAsync()).ShouldBe(0));
    }

    [Fact]
    public async Task GetAnnouncementFeed_SubordinateClosure_IncludesIndirectReportsAndDeduplicatesPaths()
    {
        var top = await EmployeeAsync();
        var middle = await EmployeeAsync();
        await ExecuteDbContextAsync(async db =>
        {
            db.EmployeeSupervisors.AddRange(
                new EmployeeSupervisor
                    { OrganizationId = DefaultOrganizationId, EmployeeId = middle, SupervisorId = top },
                new EmployeeSupervisor
                    { OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, SupervisorId = middle },
                new EmployeeSupervisor
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, SupervisorId = top,
                    Type = SupervisorType.Secondary
                });
            await db.SaveChangesAsync();
        });
        var a = await SeedAsync(author: top, all: false, subordinates: true);
        await SeedAsync(author: DefaultEmployeeId, all: false, subordinates: true);
        var (_, page) = await CreateClient()
                            .GETAsync<GetAnnouncementFeedEndpoint, AnnouncementFeedQuery, AnnouncementFeedResponse>(
                                new());
        page.Count.ShouldBe(1);
        page.Data.Select(r => r.Id).ShouldBe([a.Id]);
        await ExecuteDbContextAsync(async db =>
        {
            db.EmployeeSupervisors.RemoveRange(
                await db.EmployeeSupervisors.Where(s => s.EmployeeId == DefaultEmployeeId).ToArrayAsync());
            await db.SaveChangesAsync();
        });
        var (_, after) = await CreateClient()
                             .GETAsync<GetAnnouncementFeedEndpoint, AnnouncementFeedQuery, AnnouncementFeedResponse>(
                                 new());
        after.Count.ShouldBe(0);
    }

    [Fact]
    public async Task GetAnnouncementFeed_BranchDepartmentIntersection_UsesCurrentAssignment()
    {
        var dept = await DepartmentAsync();
        var a = await SeedAsync(all: false, branches: [DefaultBranchId], departments: [dept]);
        var (_, before) = await CreateClient()
                              .GETAsync<GetAnnouncementFeedEndpoint, AnnouncementFeedQuery, AnnouncementFeedResponse>(
                                  new());
        before.Count.ShouldBe(0);
        await ExecuteDbContextAsync(async db =>
        {
            var assignment = await db.EmployeeAssignments.SingleAsync(e => e.EmployeeId == DefaultEmployeeId);
            assignment.DepartmentId = dept;
            await db.SaveChangesAsync();
        });
        var (_, after) = await CreateClient()
                             .GETAsync<GetAnnouncementFeedEndpoint, AnnouncementFeedQuery, AnnouncementFeedResponse>(
                                 new());
        after.Count.ShouldBe(1);
        after.Data.Select(r => r.Id).ShouldBe([a.Id]);
    }

    [Fact]
    public async Task GetAnnouncementFeed_DeletedBranchTarget_DoesNotBecomeWildcard()
    {
        var other = await BranchAsync();
        await SeedAsync(all: false, branches: [other]);
        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Remove(await db.Branches.SingleAsync(b => b.Id == other));
            await db.SaveChangesAsync();
        });
        var (_, page) = await CreateClient()
                            .GETAsync<GetAnnouncementFeedEndpoint, AnnouncementFeedQuery, AnnouncementFeedResponse>(
                                new());
        page.Count.ShouldBe(0);
    }

    [Fact]
    public async Task GetAnnouncementFeed_InvalidGridField_Returns400()
    {
        await SeedAsync();
        var (http, _) = await CreateClient()
                            .GETAsync<GetAnnouncementFeedEndpoint, AnnouncementFeedQuery, AnnouncementFeedResponse>(
                                new() { Filter = "Capabilities=anything" });
        http.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}