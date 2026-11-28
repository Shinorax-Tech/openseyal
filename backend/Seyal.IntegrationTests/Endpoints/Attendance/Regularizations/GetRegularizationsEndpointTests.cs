using System.Text.Json;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Regularizations;
using Seyal.Features.Common.Schema;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Regularizations;

public class GetRegularizationsEndpointTests(SeyalAppFixture app) : RegularizationTestBase(app)
{
    [Fact]
    public void SchemaIsDiscoverableWithoutBatchApprovalLimits()
    {
        var schemas = SchemaRegistry.AllSchemas;
        schemas.ContainsKey("AttendanceRegularizations").ShouldBeTrue();
        var json = JsonSerializer.Serialize(schemas["AttendanceRegularizations"]);
        json.ShouldNotContain("MaxApprove");
        json.ShouldNotContain("MaxReject");
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task ScopedReadersAndManagersCanListCapturedBranch(bool manage)
    {
        var request = await SubmitAsync();
        App.StorageServiceMock.SetupGet(s => s.PublicCdnPrefix).Returns("https://avatars.test/");
        await ExecuteDbContextAsync(async db =>
        {
            db.ProfileImages.Add(
                new()
                {
                    EmployeeId = DefaultEmployeeId, Type = ImageType.Employee,
                    ObjectKey = "public/employees/avatar.png"
                });
            await db.SaveChangesAsync();
        });
        var permission = manage ? AppPermissions.AttendanceManage : AppPermissions.AttendanceRead;
        var client = await CreateApproverClientAsync();
        client.DefaultRequestHeaders.Add("X-Test-Permissions", permission);
        client.DefaultRequestHeaders.Add(
            "X-Test-PermissionScopes",
            JsonSerializer.Serialize(new[] { new PermissionScopeClaim(permission, false, [DefaultBranchId]) }));
        var (_, body) =
            await client.GETAsync<GetRegularizationsEndpoint, RegularizationListQuery, Paging<RegularizationResponse>>(
                new());
        body.Count.ShouldBe(1);
        body.Data.Single().Id.ShouldBe(request.Id);
        body.Data.Single().EmployeeProfileImageUrl.ShouldBe("https://avatars.test/public/employees/avatar.png");
    }

    [Fact]
    public async Task AssignedApproverSeesRequestWithoutSupervisorRelationship()
    {
        var request = await SubmitAsync();
        var client = await CreateApproverClientAsync();
        client.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        var (_, hidden) =
            await client.GETAsync<GetRegularizationsEndpoint, RegularizationListQuery, Paging<RegularizationResponse>>(
                new());
        hidden.Count.ShouldBe(1);
        var actor = Guid.Parse(client.DefaultRequestHeaders.GetValues("X-Test-EmployeeId").Single());
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Employees.SingleAsync(e => e.Id == DefaultEmployeeId)).Supervisors.Add(
                new() { OrganizationId = DefaultOrganizationId, SupervisorId = actor });
            await db.SaveChangesAsync();
        });
        var (_, visible) =
            await client.GETAsync<GetRegularizationsEndpoint, RegularizationListQuery, Paging<RegularizationResponse>>(
                new());
        visible.Count.ShouldBe(1);
        visible.Data.Single().Id.ShouldBe(request.Id);
    }
}