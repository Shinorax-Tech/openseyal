using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.Designations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Designations;

public class DeleteDesignationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeleteDesignation_SoftDelete_Succeeds()
    {
        var designationId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = $"Dept_{Guid.NewGuid():N}"
            };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var designation = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id,
                Title = $"ToSoftDelete_{Guid.NewGuid():N}"
            };
            db.Designations.Add(designation);
            await db.SaveChangesAsync();

            var freshDesignation = await db.Designations.AsNoTracking().FirstAsync(d => d.Id == designation.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshDesignation.xmin);
            designationId = designation.Id;
        });

        var request = new DeleteDesignationRequest { Id = designationId };
        var client = CreateIdempotentClient(ifMatch);

        var (rsp, _) =
            await client.DELETEAsync<DeleteDesignationEndpoint, DeleteDesignationRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var queryResult = await FindEntityAsync<Designation>(designationId);
        queryResult.ShouldBeNull();

        var softDeleted = await FindEntityAsync<Designation>(designationId, true);
        softDeleted.ShouldNotBeNull();
        softDeleted.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task DeleteDesignation_WithEmployees_ReturnsConflict()
    {
        var designationId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = $"Dept_{Guid.NewGuid():N}"
            };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var designation = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = $"Occupied_{Guid.NewGuid():N}"
            };
            db.Designations.Add(designation);

            var userId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = userId, ClerkId = $"c_{userId:N}", Email = $"u_{userId:N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });

            var emp = new Employee
            {
                UserId = userId,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId,
                        DepartmentId = dept.Id, DesignationId = designation.Id
                    }
                ]
            };
            db.Employees.Add(emp);
            await db.SaveChangesAsync();

            var freshDesignation = await db.Designations.AsNoTracking().FirstAsync(d => d.Id == designation.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshDesignation.xmin);
            designationId = designation.Id;
        });

        var request = new DeleteDesignationRequest { Id = designationId };
        var client = CreateIdempotentClient(ifMatch);

        var (rsp, _) =
            await client.DELETEAsync<DeleteDesignationEndpoint, DeleteDesignationRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("employee(s) are currently assigned to it.");
    }

    [Fact]
    public async Task DeleteDesignation_WithSubDesignations_ReturnsConflict()
    {
        var parentId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = $"Dept_{Guid.NewGuid():N}"
            };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var parent = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = $"Parent_{Guid.NewGuid():N}"
            };
            db.Designations.Add(parent);
            await db.SaveChangesAsync();

            var child = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = $"Child_{Guid.NewGuid():N}",
                ParentDesignationId = parent.Id
            };
            db.Designations.Add(child);
            await db.SaveChangesAsync();

            var freshParent = await db.Designations.AsNoTracking().FirstAsync(d => d.Id == parent.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshParent.xmin);
            parentId = parent.Id;
        });

        var request = new DeleteDesignationRequest { Id = parentId };
        var client = CreateIdempotentClient(ifMatch);

        var (rsp, _) =
            await client.DELETEAsync<DeleteDesignationEndpoint, DeleteDesignationRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("is the parent of 1 other designation(s).");
    }
}