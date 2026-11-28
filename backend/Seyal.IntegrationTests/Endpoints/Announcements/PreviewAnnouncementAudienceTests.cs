using System.Net;
using FastEndpoints;
using Seyal.Features.Announcements;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Announcements;

public class PreviewAnnouncementAudienceTests(SeyalAppFixture app) : AnnouncementTestBase(app)
{
    [Fact]
    public async Task PreviewAnnouncementAudience_DesignationsAcrossBranches_SelectsAllIdsAndChecksEveryScope()
    {
        var firstDepartment = await DepartmentAsync();
        var first = await DesignationAsync(firstDepartment);
        var secondBranch = await BranchAsync();
        var secondDepartment = await DepartmentAsync(secondBranch);
        var second = await DesignationAsync(secondDepartment);
        await EmployeeAsync(department: firstDepartment, designation: first);
        await EmployeeAsync(secondBranch, secondDepartment, second);
        await EmployeeAsync(department: firstDepartment); // Not a selected designation.
        var req = new AnnouncementAudiencePreviewInput
            { AudienceGroups = [new() { DesignationIds = [first, second, first] }] };
        var both = new UserPermissionScope(false, new HashSet<Guid> { DefaultBranchId, secondBranch });
        var (http, preview) = await Scoped(both)
                                  .POSTAsync<PreviewAnnouncementAudienceEndpoint, AnnouncementAudiencePreviewInput,
                                      AnnouncementAudiencePreviewResponse>(req);
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        preview.RecipientCount.ShouldBe(2);
        var create = Input();
        create.TargetAllEmployees = false;
        Group(create).DesignationIds = Group(req).DesignationIds;
        var announcement = await CreateAsync(create, Scoped(both));
        announcement.AudienceGroups[0].DesignationTargets.Select(t => t.Id).OrderBy(id => id)
                    .ShouldBe(new[] { first, second }.OrderBy(id => id));
        var (managed, _) = await Scoped(both)
                               .GETAsync<GetAnnouncementEndpoint, AnnouncementIdRequest, AnnouncementResponse>(
                                   new() { Id = announcement.Id });
        managed.StatusCode.ShouldBe(HttpStatusCode.OK);
        var (denied, _) = await Scoped(new(false, new HashSet<Guid> { DefaultBranchId }))
                              .POSTAsync<PreviewAnnouncementAudienceEndpoint, AnnouncementAudiencePreviewInput,
                                  AnnouncementAudiencePreviewResponse>(req);
        denied.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PreviewAnnouncementAudience_Designations_IntersectDepartmentAndDesignation()
    {
        var first = await DepartmentAsync();
        var designation = await DesignationAsync(first);
        await EmployeeAsync(department: first, designation: designation);
        await EmployeeAsync(department: first, designation: await DesignationAsync(first, "Engineer"));
        var req = new AnnouncementAudiencePreviewInput
            { AudienceGroups = [new() { DepartmentIds = [first], DesignationIds = [designation] }] };
        var (http, preview) = await CreateIdempotentClient()
                                  .POSTAsync<PreviewAnnouncementAudienceEndpoint, AnnouncementAudiencePreviewInput,
                                      AnnouncementAudiencePreviewResponse>(req);
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        preview.RecipientCount.ShouldBe(1);
        Group(req).DepartmentIds = [await DepartmentAsync(await BranchAsync())];
        var (_, empty) = await CreateIdempotentClient()
                             .POSTAsync<PreviewAnnouncementAudienceEndpoint, AnnouncementAudiencePreviewInput,
                                 AnnouncementAudiencePreviewResponse>(req);
        empty.RecipientCount.ShouldBe(0);
    }

    [Fact]
    public async Task PreviewAnnouncementAudience_MixedScopes_CombinesBranchAndDepartmentGrants()
    {
        var second = await BranchAsync();
        var department = await DepartmentAsync(second);
        await EmployeeAsync(second, department);
        var scope = new UserPermissionScope(
            false,
            new HashSet<Guid> { DefaultBranchId },
            new HashSet<Guid> { department });
        var (http, preview) = await Scoped(scope)
                                  .POSTAsync<PreviewAnnouncementAudienceEndpoint, AnnouncementAudiencePreviewInput,
                                      AnnouncementAudiencePreviewResponse>(
                                      new() { AudienceGroups = [new() { DepartmentIds = [department] }] });
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        preview.RecipientCount.ShouldBe(1);
    }
}