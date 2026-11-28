using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.Branches;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Branches;

public class DeleteBranchTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeleteBranch_SoftDelete_Succeeds()
    {
        var branchId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch { OrganizationId = DefaultOrganizationId, Name = "ToDelete", Code = "DEL-1" };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();

            var freshBranch = await db.Branches.AsNoTracking().FirstAsync(b => b.Id == branch.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshBranch.xmin);
            branchId = branch.Id;
        });

        var request = new DeleteBranchRequest { Id = branchId };
        var client = CreateIdempotentClient(ifMatch);

        var (rsp, _) = await client.DELETEAsync<DeleteBranchEndpoint, DeleteBranchRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var queryBranch = await FindEntityAsync<Branch>(branchId);
        queryBranch.ShouldBeNull();

        var softDeleted = await FindEntityAsync<Branch>(branchId, true);
        softDeleted.ShouldNotBeNull();
        softDeleted.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task DeleteBranch_HQWhenOthersExist_ReturnsConflict()
    {
        var branchHqId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var branchHq = new Branch
                { OrganizationId = DefaultOrganizationId, Name = "HQ", Code = "HQ-DEL", IsHq = true };
            var branchStandard = new Branch
                { OrganizationId = DefaultOrganizationId, Name = "Standard", Code = "STD-DEL", IsHq = false };

            await db.Branches.AddRangeAsync(branchHq, branchStandard);
            await db.SaveChangesAsync();

            var freshHq = await db.Branches.AsNoTracking().FirstAsync(b => b.Id == branchHq.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshHq.xmin);
            branchHqId = branchHq.Id;
        });

        var request = new DeleteBranchRequest { Id = branchHqId };
        var client = CreateIdempotentClient(ifMatch);

        var (rsp, _) = await client.DELETEAsync<DeleteBranchEndpoint, DeleteBranchRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Cannot delete the HQ branch. Please assign HQ status to another branch first.");
    }

    [Fact]
    public async Task DeleteBranch_WithEmployees_ReturnsConflict()
    {
        var branchId = Guid.Empty;
        var ifMatch = string.Empty;
        var employeeId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
                { OrganizationId = DefaultOrganizationId, Name = "Occupied Branch", Code = "OCC-1", IsHq = false };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();

            var employee =
                await db.Employees.Include(e => e.Assignments)
                        .FirstAsync(e => e.OrganizationId == DefaultOrganizationId);
            employee.Assignments.Single().BranchId = branch.Id;
            await db.SaveChangesAsync();

            var freshBranch = await db.Branches.AsNoTracking().FirstAsync(b => b.Id == branch.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshBranch.xmin);
            branchId = branch.Id;
            employeeId = employee.Id;
        });

        var request = new DeleteBranchRequest { Id = branchId };
        var client = CreateIdempotentClient(ifMatch);

        var (rsp, _) = await client.DELETEAsync<DeleteBranchEndpoint, DeleteBranchRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("because employees are currently assigned to it");

        await ExecuteDbContextAsync(async db =>
        {
            var emp = await db.Employees.Include(e => e.Assignments).FirstAsync(e => e.Id == employeeId);
            db.EmployeeAssignments.RemoveRange(emp.Assignments);
            emp.Assignments.Clear();
            await db.SaveChangesAsync();
        });
    }
}