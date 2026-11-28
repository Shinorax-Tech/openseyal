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

public class BatchDeleteDesignationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(false), InlineData(true)]
    public async Task BatchDeleteDesignation_HistoricalAssignments_DeletesOnlyVacatedDesignation(bool cancelled)
    {
        var oldId = Guid.Empty;
        var currentId = Guid.Empty;
        var employeeId = Guid.Empty;
        var oldToken = string.Empty;
        var currentToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var department = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = $"History_{Guid.NewGuid():N}"
            };
            db.Departments.Add(department);
            var oldEntity = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = department.Id, Title = $"Old_{Guid.NewGuid():N}"
            };
            var currentEntity = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = department.Id,
                Title = $"Current_{Guid.NewGuid():N}"
            };
            db.Designations.AddRange(oldEntity, currentEntity);

            var user = new User
            {
                OrganizationId = DefaultOrganizationId, ClerkId = $"history_{Guid.NewGuid():N}",
                Email = $"history_{Guid.NewGuid():N}@test.com"
            };
            db.Users.Add(user);
            var employee = new Employee
            {
                OrganizationId = DefaultOrganizationId, UserId = user.Id, JoinedAt = new(2000, 1, 1),
                Status = EmployeeStatus.Active
            };
            employee.Assignments.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id, BranchId = DefaultBranchId,
                    DepartmentId = department.Id, DesignationId = oldEntity.Id,
                    EffectiveFrom = employee.JoinedAt,
                    EffectiveTo = cancelled ? null : new DateOnly(2010, 1, 1),
                    CancelledAt = cancelled ? new DateTime(2010, 1, 1, 0, 0, 0, DateTimeKind.Utc) : null
                });
            employee.Assignments.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id, BranchId = DefaultBranchId,
                    DepartmentId = department.Id, DesignationId = currentEntity.Id,
                    EffectiveFrom = new(2010, 1, 1)
                });
            db.Employees.Add(employee);
            await db.SaveChangesAsync();

            oldId = oldEntity.Id;
            currentId = currentEntity.Id;
            employeeId = employee.Id;
            oldToken = ConcurrencyTokenHelper.ToHeader(oldEntity.xmin);
            currentToken = ConcurrencyTokenHelper.ToHeader(currentEntity.xmin);
        });

        var request = new BatchDeleteDesignationRequest
        {
            Items =
            [
                new() { Id = oldId, IfMatch = oldToken },
                new() { Id = currentId, IfMatch = currentToken }
            ]
        };
        var (rsp, res) = await CreateIdempotentClient()
                             .POSTAsync<BatchDeleteDesignationEndpoint, BatchDeleteDesignationRequest,
                                 BatchOperationResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Successful.Count.ShouldBe(1);
        res.Successful[0].Id.ShouldBe(oldId);
        res.Successful[0].Status.ShouldBe(204);
        res.Failed.Count.ShouldBe(1);
        res.Failed[0].Index.ShouldBe(1);
        res.Failed[0].Status.ShouldBe(409);
        res.Failed[0].Errors.ShouldContainKey("Employees");
        (await FindEntityAsync<Designation>(oldId)).ShouldBeNull();
        (await FindEntityAsync<Designation>(oldId, true))!.DeletedAt.ShouldNotBeNull();
        (await FindEntityAsync<Designation>(currentId)).ShouldNotBeNull();
        await ExecuteDbContextAsync(async db =>
        {
            var history = await db.EmployeeAssignments.AsNoTracking()
                                  .Where(a => a.EmployeeId == employeeId).ToListAsync();
            history.Count.ShouldBe(2);
            history.Count(a => a.DesignationId == oldId).ShouldBe(1);
            history.Count(a => a.DesignationId == currentId).ShouldBe(1);
        });
    }

    [Fact]
    public async Task BatchDeleteDesignation_SoftDeletesLeaves_Succeeds()
    {
        var d1Id = Guid.Empty;
        var d2Id = Guid.Empty;
        var t1 = string.Empty;
        var t2 = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = $"Dept_{Guid.NewGuid():N}"
            };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var d1 = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = $"DelLeaf1_{Guid.NewGuid():N}"
            };
            var d2 = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = $"DelLeaf2_{Guid.NewGuid():N}"
            };
            await db.Designations.AddRangeAsync(d1, d2);
            await db.SaveChangesAsync();

            var fresh1 = await db.Designations.AsNoTracking().FirstAsync(d => d.Id == d1.Id);
            var fresh2 = await db.Designations.AsNoTracking().FirstAsync(d => d.Id == d2.Id);

            d1Id = d1.Id;
            d2Id = d2.Id;
            t1 = ConcurrencyTokenHelper.ToHeader(fresh1.xmin);
            t2 = ConcurrencyTokenHelper.ToHeader(fresh2.xmin);
        });

        var request = new BatchDeleteDesignationRequest
        {
            Items =
            [
                new() { Id = d1Id, IfMatch = t1 },
                new() { Id = d2Id, IfMatch = t2 }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<BatchDeleteDesignationEndpoint, BatchDeleteDesignationRequest, BatchOperationResponse>(
                    request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.Successful.Count.ShouldBe(2);

        var hidden1 = await FindEntityAsync<Designation>(d1Id);
        hidden1.ShouldBeNull();

        var softDeleted1 = await FindEntityAsync<Designation>(d1Id, true);
        softDeleted1.ShouldNotBeNull();
        softDeleted1.DeletedAt.ShouldNotBeNull();

        var hidden2 = await FindEntityAsync<Designation>(d2Id);
        hidden2.ShouldBeNull();

        var softDeleted2 = await FindEntityAsync<Designation>(d2Id, true);
        softDeleted2.ShouldNotBeNull();
        softDeleted2.DeletedAt.ShouldNotBeNull();
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task BatchDeleteDesignation_MixedDeletes_ReturnsPartialSuccess(bool occupiedFirst)
    {
        var leafId = Guid.Empty;
        var parentId = Guid.Empty;
        var occupiedId = Guid.Empty;
        var tLeaf = string.Empty;
        var tParent = string.Empty;
        var tOccupied = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = $"Dept_{Guid.NewGuid():N}"
            };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var leaf = new Designation
                { OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = $"Leaf_{Guid.NewGuid():N}" };
            var parent = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = $"Parent_{Guid.NewGuid():N}"
            };
            await db.Designations.AddRangeAsync(leaf, parent);
            await db.SaveChangesAsync();

            var child = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = $"Child_{Guid.NewGuid():N}",
                ParentDesignationId = parent.Id
            };
            db.Designations.Add(child);
            await db.SaveChangesAsync();

            var occupied = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = $"Occupied_{Guid.NewGuid():N}"
            };
            db.Designations.Add(occupied);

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
                        DepartmentId = dept.Id, DesignationId = occupied.Id
                    }
                ]
            };
            db.Employees.Add(emp);
            await db.SaveChangesAsync();

            var freshLeaf = await db.Designations.AsNoTracking().FirstAsync(d => d.Id == leaf.Id);
            var freshParent = await db.Designations.AsNoTracking().FirstAsync(d => d.Id == parent.Id);
            var freshOcc = await db.Designations.AsNoTracking().FirstAsync(d => d.Id == occupied.Id);

            leafId = leaf.Id;
            parentId = parent.Id;
            occupiedId = occupied.Id;
            tLeaf = ConcurrencyTokenHelper.ToHeader(freshLeaf.xmin);
            tParent = ConcurrencyTokenHelper.ToHeader(freshParent.xmin);
            tOccupied = ConcurrencyTokenHelper.ToHeader(freshOcc.xmin);
        });

        var request = new BatchDeleteDesignationRequest
        {
            Items =
            [
                new() { Id = leafId, IfMatch = tLeaf },            // Index 0: OK (204 equivalence)
                new() { Id = occupiedId, IfMatch = tOccupied },    // Index 1: Fail (409 Occupied)
                new() { Id = parentId, IfMatch = tParent },        // Index 2: Fail (409 Orphaned Child)
                new() { Id = Guid.NewGuid(), IfMatch = "\"100\"" } // Index 3: Fail (404)
            ]
        };

        if (occupiedFirst)
            (request.Items[0], request.Items[1]) = (request.Items[1], request.Items[0]);

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<BatchDeleteDesignationEndpoint, BatchDeleteDesignationRequest, BatchOperationResponse>(
                    request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(4);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(3);

        res.Successful.Any(s => s.Id == leafId).ShouldBeTrue();

        var occFail = res.Failed.First(f => f.Index == (occupiedFirst ? 0 : 1));
        occFail.Status.ShouldBe(409);
        occFail.Errors["Employees"][0].ShouldContain("Cannot delete with active employees.");

        var parentFail = res.Failed.First(f => f.Index == 2);
        parentFail.Status.ShouldBe(409);
        parentFail.Errors["SubDesignations"][0].ShouldContain("Active sub-designations exist.");

        var notFoundFail = res.Failed.First(f => f.Index == 3);
        notFoundFail.Status.ShouldBe(404);
        notFoundFail.Errors["Id"][0].ShouldContain("Not found.");

        (await FindEntityAsync<Designation>(leafId)).ShouldBeNull();
        (await FindEntityAsync<Designation>(occupiedId)).ShouldNotBeNull();
        (await FindEntityAsync<Designation>(parentId)).ShouldNotBeNull();
        await ExecuteDbContextAsync(async db =>
        {
            var assignment = await db.EmployeeAssignments.AsNoTracking()
                                     .SingleAsync(a => a.DesignationId == occupiedId);
            assignment.DesignationId.ShouldBe(occupiedId);
        });
    }

    [Fact]
    public async Task BatchDeleteDesignation_StaleIfMatch_ReturnsConcurrencyFailure()
    {
        var validId = Guid.Empty;
        var staleId = Guid.Empty;
        var tValid = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = $"Dept_{Guid.NewGuid():N}"
            };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var d1 = new Designation
                { OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = $"Valid_{Guid.NewGuid():N}" };
            var d2 = new Designation
                { OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = $"Stale_{Guid.NewGuid():N}" };
            await db.Designations.AddRangeAsync(d1, d2);
            await db.SaveChangesAsync();

            var fresh1 = await db.Designations.AsNoTracking().FirstAsync(d => d.Id == d1.Id);
            validId = d1.Id;
            staleId = d2.Id;
            tValid = ConcurrencyTokenHelper.ToHeader(fresh1.xmin);
        });

        var request = new BatchDeleteDesignationRequest
        {
            Items =
            [
                new() { Id = validId, IfMatch = tValid },
                new() { Id = staleId, IfMatch = "\"999999\"" } // Modified by another user
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<BatchDeleteDesignationEndpoint, BatchDeleteDesignationRequest, BatchOperationResponse>(
                    request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(2);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(1);

        var failItem = res.Failed.First(f => f.Index == 1);
        failItem.Status.ShouldBe(412);
    }
}