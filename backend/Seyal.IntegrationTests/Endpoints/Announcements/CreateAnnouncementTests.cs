using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Announcements;
using Seyal.Domain.Enums;
using Seyal.Features.Announcements;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Announcements;

public class CreateAnnouncementTests(SeyalAppFixture app) : AnnouncementTestBase(app)
{
    [Fact]
    public async Task CreateAnnouncement_DesignationOnly_AuthorizesDepartmentScopeAndPersistsNamedTargets()
    {
        var department = await DepartmentAsync();
        var designation = await DesignationAsync(department);
        var req = Input();
        req.TargetAllEmployees = false;
        Group(req).DesignationIds = [designation, designation];
        var scope = new UserPermissionScope(false, new HashSet<Guid>(), new HashSet<Guid> { department });
        var result = await CreateAsync(req, Scoped(scope));
        result.AudienceGroups[0].DesignationTargets.Select(t => t.Id).ShouldBe([designation]);
        result.AudienceGroups[0].DesignationTargets.Single().Name.ShouldBe("Manager");
        var (read, _) = await Scoped(scope)
                            .GETAsync<GetAnnouncementEndpoint, AnnouncementIdRequest, AnnouncementResponse>(
                                new() { Id = result.Id });
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        Group(req).DepartmentIds = [department];
        Group(req).DesignationIds = [await DesignationAsync(await DepartmentAsync(await BranchAsync()))];
        var (denied, _) = await Scoped(scope)
                              .POSTAsync<CreateAnnouncementEndpoint, CreateAnnouncementRequest, AnnouncementResponse>(
                                  req);
        denied.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CreateAnnouncement_DesignationWithOrganizationTarget_Returns400()
    {
        var req = Input();
        Group(req).DesignationIds = [await DesignationAsync(await DepartmentAsync())];
        var (http, _) = await CreateIdempotentClient()
                            .POSTAsync<CreateAnnouncementEndpoint, CreateAnnouncementRequest,
                                AnnouncementResponse>(req);
        http.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateAnnouncement_MissingDesignation_Returns404()
    {
        var req = Input();
        req.TargetAllEmployees = false;
        Group(req).DesignationIds = [Guid.NewGuid()];
        var (http, _) = await CreateIdempotentClient()
                            .POSTAsync<CreateAnnouncementEndpoint, CreateAnnouncementRequest,
                                AnnouncementResponse>(req);
        http.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task CreateAnnouncement_Draft_PersistsTargetsAndCapabilities()
    {
        var req = Input();
        req.TargetAllEmployees = false;
        Group(req).BranchIds = [DefaultBranchId, DefaultBranchId];
        var response = await CreateAsync(req);
        response.Status.ShouldBe(AnnouncementStatus.Draft);
        response.AudienceGroups[0].BranchTargets.Select(t => t.Id).ShouldBe([DefaultBranchId]);
        response.AudienceGroups[0].BranchTargets[0].Name.ShouldBe("Default HQ Branch");
        response.AuthorName.ShouldBe("Test User");
        response.Capabilities.CanPublish.ShouldBeTrue();
        (await FindEntityAsync<Announcement>(response.Id))!.Title.ShouldBe(req.Title);
    }

    [Theory, InlineData(false, false), InlineData(true, true)]
    public async Task CreateAnnouncement_InvalidAudience_Returns400(bool all, bool subordinates)
    {
        var req = Input();
        req.TargetAllEmployees = all;
        Group(req).TargetSubordinatesOnly = subordinates;
        var (http, _) = await CreateIdempotentClient()
                            .POSTAsync<CreateAnnouncementEndpoint, CreateAnnouncementRequest,
                                AnnouncementResponse>(req);
        http.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateAnnouncement_ScopedGrant_RejectsOrganizationAndAcceptsDepartmentInBranch()
    {
        var branchScope = new UserPermissionScope(false, new HashSet<Guid> { DefaultBranchId });
        var (denied, _) = await Scoped(branchScope)
                              .POSTAsync<CreateAnnouncementEndpoint, CreateAnnouncementRequest, AnnouncementResponse>(
                                  Input());
        denied.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var req = Input();
        req.TargetAllEmployees = false;
        Group(req).DepartmentIds = [await DepartmentAsync()];
        var result = await CreateAsync(req, Scoped(branchScope));
        result.AudienceGroups[0].DepartmentTargets.Length.ShouldBe(1);
    }

    [Fact]
    public async Task CreateAnnouncement_DepartmentGrant_DoesNotGrantWholeBranch()
    {
        var dept = await DepartmentAsync();
        var scope = new UserPermissionScope(false, new HashSet<Guid>(), new HashSet<Guid> { dept });
        var req = Input();
        req.TargetAllEmployees = false;
        Group(req).BranchIds = [DefaultBranchId];
        var (http, _) = await Scoped(scope)
                            .POSTAsync<CreateAnnouncementEndpoint, CreateAnnouncementRequest,
                                AnnouncementResponse>(req);
        http.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        Group(req).DepartmentIds = [dept];
        await CreateAsync(req, Scoped(scope));
    }

    [Fact]
    public async Task CreateAnnouncement_TreeOnlyGrant_RequiresSubordinateRestriction()
    {
        var scope = new UserPermissionScope(false, new HashSet<Guid>(), AllowsDirectReportsOnly: true);
        var req = Input();
        req.TargetAllEmployees = false;
        Group(req).BranchIds = [DefaultBranchId];
        var (http, _) = await Scoped(scope)
                            .POSTAsync<CreateAnnouncementEndpoint, CreateAnnouncementRequest,
                                AnnouncementResponse>(req);
        http.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        Group(req).TargetSubordinatesOnly = true;
        await CreateAsync(req, Scoped(scope));
    }

    [Fact]
    public async Task CreateAnnouncement_IdempotentReplay_DoesNotDuplicate()
    {
        var client = CreateIdempotentClient();
        var first = await CreateAsync(client: client);
        var second = await CreateAsync(client: client);
        second.Id.ShouldBe(first.Id);
    }

    [Fact]
    public async Task CreateAnnouncement_NoPermission_Returns403()
    {
        var client = CreateIdempotentClient();
        client.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        var (http, _) =
            await client
                .POSTAsync<CreateAnnouncementEndpoint, CreateAnnouncementRequest, AnnouncementResponse>(Input());
        http.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CreateAnnouncement_EmptyIntersection_DoesNotAuthorizeForeignDepartment()
    {
        var otherDepartment = await DepartmentAsync(await BranchAsync());
        var req = Input();
        req.TargetAllEmployees = false;
        Group(req).BranchIds = [DefaultBranchId];
        Group(req).DepartmentIds = [otherDepartment];
        var (http, _) = await Scoped(new(false, new HashSet<Guid> { DefaultBranchId }))
                            .POSTAsync<CreateAnnouncementEndpoint, CreateAnnouncementRequest,
                                AnnouncementResponse>(req);
        http.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}