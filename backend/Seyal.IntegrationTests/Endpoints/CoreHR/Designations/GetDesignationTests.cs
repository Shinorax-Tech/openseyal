using System.Net;
using System.Text.Json;
using FastEndpoints;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Designations;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Designations;

public class GetDesignationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetDesignation_Success_ReturnsProjectedData()
    {
        var designationId = Guid.Empty;
        var deptId = Guid.Empty;
        var title = $"FlatTest_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = $"Dept_{Guid.NewGuid():N}"
            };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var designation = new Designation
                { OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = title };
            db.Designations.Add(designation);
            await db.SaveChangesAsync();

            designationId = designation.Id;
            deptId = dept.Id;
        });

        var request = new GetDesignationRequest { Id = designationId };
        var client = CreateClient();

        var (rsp, res) =
            await client.GETAsync<GetDesignationEndpoint, GetDesignationRequest, DesignationResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        rsp.Headers.ETag.ShouldNotBeNull();
        rsp.Headers.ETag.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        res.Id.ShouldBe(designationId);
        res.Title.ShouldBe(title);
        res.DepartmentId.ShouldBe(deptId);
        res.BranchId.ShouldBe(DefaultBranchId);
        res.BranchName.ShouldNotBeNullOrWhiteSpace();
        res.Level.ShouldBe(0); // Flat endpoint defaults level to 0
    }

    [Fact]
    public async Task GetDesignation_OutsideBranchScope_ReturnsNotFound()
    {
        var otherDesignationId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var otherBranch = new Branch
                { Id = Guid.NewGuid(), OrganizationId = DefaultOrganizationId, Name = "Other Branch", Code = "OB" };
            var otherDept = new Department
            {
                Id = Guid.NewGuid(), OrganizationId = DefaultOrganizationId, BranchId = otherBranch.Id,
                Name = "Other Dept"
            };
            db.Branches.Add(otherBranch);
            db.Departments.Add(otherDept);

            var otherDesignation = new Designation
                { OrganizationId = DefaultOrganizationId, DepartmentId = otherDept.Id, Title = "Hidden Designation" };
            db.Designations.Add(otherDesignation);
            await db.SaveChangesAsync();
            otherDesignationId = otherDesignation.Id;
        });

        var request = new GetDesignationRequest { Id = otherDesignationId };
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.EmployeesRead);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[] { new PermissionScopeClaim(AppPermissions.EmployeesRead, false, [DefaultBranchId]) }));
        });

        var (rsp, _) = await client.GETAsync<GetDesignationEndpoint, GetDesignationRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        rsp.Headers.ETag.ShouldBeNull();
    }
}