using System.Net;
using System.Text.Json;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Branches;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Branches;

public class GetBranchTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(AppPermissions.OrganizationManage), InlineData(AppPermissions.EmployeesRead),
     InlineData(AppPermissions.EmployeesManage), InlineData(AppPermissions.AttendanceManage),
     InlineData(AppPermissions.PayrollRead)]
    public async Task BranchReads_WithSingleAlternativePermission_ReturnOk(string permission)
    {
        using var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-Permissions", permission));
        var (detail, branch) = await client.GETAsync<GetBranchEndpoint, GetBranchRequest, BranchResponse>(
                                   new() { Id = DefaultBranchId });
        detail.StatusCode.ShouldBe(HttpStatusCode.OK);
        branch.Id.ShouldBe(DefaultBranchId);

        var (list, branches) =
            await client.GETAsync<GetBranchesEndpoint, GetBranchesRequest, Paging<BranchResponse>>(new());
        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        branches.Count.ShouldBe(1);
        branches.Data.Single().Id.ShouldBe(DefaultBranchId);
    }

    [Fact]
    public async Task BranchReads_WithoutAnyAlternativePermission_ReturnForbidden()
    {
        using var client =
            CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.RolesManage));
        var (detail, _) = await client.GETAsync<GetBranchEndpoint, GetBranchRequest, BranchResponse>(
                              new() { Id = DefaultBranchId });
        detail.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var (list, _) = await client.GETAsync<GetBranchesEndpoint, GetBranchesRequest, Paging<BranchResponse>>(new());
        list.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task BranchReads_WithSingleScopedPermission_ExcludeOtherBranches()
    {
        var hiddenId = Guid.NewGuid();
        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(
                new() { Id = hiddenId, OrganizationId = DefaultOrganizationId, Name = "Hidden", Code = "HIDDEN" });
            await db.SaveChangesAsync();
        });
        using var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.EmployeesRead);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[]
                    {
                        new PermissionScopeClaim(AppPermissions.EmployeesRead, false, [DefaultBranchId])
                    }));
        });
        var (allowed, branch) = await client.GETAsync<GetBranchEndpoint, GetBranchRequest, BranchResponse>(
                                    new() { Id = DefaultBranchId });
        allowed.StatusCode.ShouldBe(HttpStatusCode.OK);
        branch.Id.ShouldBe(DefaultBranchId);
        var (hidden, _) =
            await client.GETAsync<GetBranchEndpoint, GetBranchRequest, BranchResponse>(new() { Id = hiddenId });
        hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var (list, branches) =
            await client.GETAsync<GetBranchesEndpoint, GetBranchesRequest, Paging<BranchResponse>>(new());
        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        branches.Count.ShouldBe(1);
        branches.Data.Single().Id.ShouldBe(DefaultBranchId);
    }

    [Fact]
    public async Task GetBranch_ReturnsOk()
    {
        var branchId = Guid.Empty;
        var branchCode = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
            {
                OrganizationId = DefaultOrganizationId, Name = "Read Test Branch", Code = $"RD-{Guid.NewGuid():N}"[..10]
            };
            db.Branches.Add(branch);

            var address = new Address { BranchId = branch.Id, AddressLine = "123 Branch St", City = "Branchville" };
            db.Addresses.Add(address);

            await db.SaveChangesAsync();
            branchId = branch.Id;
            branchCode = branch.Code;
        });

        var request = new GetBranchRequest { Id = branchId };
        var client = CreateClient();

        var (rsp, res) = await client.GETAsync<GetBranchEndpoint, GetBranchRequest, BranchResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(branchId);
        res.Name.ShouldBe("Read Test Branch");
        res.Code.ShouldBe(branchCode);
        res.EmployeeCodePattern.ShouldBe("{BRANCH_CODE}-{SEQ:4}");

        res.Address.ShouldNotBeNull();
        res.Address.AddressLine.ShouldBe("123 Branch St");
        res.Address.City.ShouldBe("Branchville");
    }

    [Fact]
    public async Task GetBranches_ReturnsPaginated_AndHandlesIncludeDeleted()
    {
        var activeCode = $"ACT-{Guid.NewGuid():N}"[..10];
        var deletedCode = $"DEL-{Guid.NewGuid():N}"[..10];

        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(
                new() { OrganizationId = DefaultOrganizationId, Name = "Active Branch", Code = activeCode });
            db.Branches.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, Name = "Deleted Branch", Code = deletedCode,
                    DeletedAt = DateTime.UtcNow
                });
            await db.SaveChangesAsync();
        });

        var client = CreateClient();

        // Fetch without IncludeDeleted
        var reqActive = new GetBranchesRequest { Filter = $"Code={activeCode}|Code={deletedCode}" };
        var (rspActive, resActive) =
            await client.GETAsync<GetBranchesEndpoint, GetBranchesRequest, Paging<BranchResponse>>(reqActive);

        rspActive.StatusCode.ShouldBe(HttpStatusCode.OK);
        resActive.ShouldNotBeNull();
        resActive.Data.Count().ShouldBe(1);
        resActive.Data.First().Code.ShouldBe(activeCode);
        resActive.Data.First().EmployeeCodePattern.ShouldBe("{BRANCH_CODE}-{SEQ:4}");

        // Fetch with IncludeDeleted
        var reqDeleted = new GetBranchesRequest
            { Filter = $"Code={activeCode}|Code={deletedCode}", IncludeDeleted = true };
        var (rspDeleted, resDeleted) =
            await client.GETAsync<GetBranchesEndpoint, GetBranchesRequest, Paging<BranchResponse>>(reqDeleted);

        rspDeleted.StatusCode.ShouldBe(HttpStatusCode.OK);
        resDeleted.ShouldNotBeNull();
        resDeleted.Data.Count().ShouldBe(2);
        resDeleted.Data.Any(b => b.Code == deletedCode).ShouldBeTrue();
    }

    [Fact]
    public async Task GetBranch_UnknownId_ReturnsNotFound()
    {
        var request = new GetBranchRequest { Id = Guid.NewGuid() };
        var client = CreateClient();

        var (rsp, _) = await client.GETAsync<GetBranchEndpoint, GetBranchRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}