using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.Departments;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Departments;

public class BatchDeleteDepartmentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(false), InlineData(true)]
    public async Task BatchDeleteDepartment_HistoricalAssignments_DeletesOnlyVacatedDepartment(bool cancelled)
    {
        var oldId = Guid.Empty;
        var currentId = Guid.Empty;
        var employeeId = Guid.Empty;
        var oldToken = string.Empty;
        var currentToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var oldEntity = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = $"Old_{Guid.NewGuid():N}"
            };
            var currentEntity = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = $"Current_{Guid.NewGuid():N}"
            };
            db.Departments.AddRange(oldEntity, currentEntity);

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
                    DepartmentId = oldEntity.Id,
                    EffectiveFrom = employee.JoinedAt,
                    EffectiveTo = cancelled ? null : new DateOnly(2010, 1, 1),
                    CancelledAt = cancelled ? new DateTime(2010, 1, 1, 0, 0, 0, DateTimeKind.Utc) : null
                });
            employee.Assignments.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id, BranchId = DefaultBranchId,
                    DepartmentId = currentEntity.Id,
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

        var request = new BatchDeleteDepartmentRequest
        {
            Items =
            [
                new() { Id = oldId, IfMatch = oldToken },
                new() { Id = currentId, IfMatch = currentToken }
            ]
        };
        var (rsp, res) = await CreateIdempotentClient()
                             .POSTAsync<BatchDeleteDepartmentEndpoint, BatchDeleteDepartmentRequest,
                                 BatchOperationResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Successful.Count.ShouldBe(1);
        res.Successful[0].Id.ShouldBe(oldId);
        res.Successful[0].Status.ShouldBe(204);
        res.Failed.Count.ShouldBe(1);
        res.Failed[0].Index.ShouldBe(1);
        res.Failed[0].Status.ShouldBe(409);
        res.Failed[0].Errors.ShouldContainKey("Employees");
        (await FindEntityAsync<Department>(oldId)).ShouldBeNull();
        (await FindEntityAsync<Department>(oldId, true))!.DeletedAt.ShouldNotBeNull();
        (await FindEntityAsync<Department>(currentId)).ShouldNotBeNull();
        await ExecuteDbContextAsync(async db =>
        {
            var history = await db.EmployeeAssignments.AsNoTracking()
                                  .Where(a => a.EmployeeId == employeeId).ToListAsync();
            history.Count.ShouldBe(2);
            history.Count(a => a.DepartmentId == oldId).ShouldBe(1);
            history.Count(a => a.DepartmentId == currentId).ShouldBe(1);
        });
    }

    [Fact]
    public async Task BatchDeleteDepartment_SoftDelete_Succeeds()
    {
        var d1Id = Guid.Empty;
        var d2Id = Guid.Empty;
        var t1 = string.Empty;
        var t2 = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var d1 = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId,
                Name = $"BatchDel1_{Guid.NewGuid():N}"
            };
            var d2 = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId,
                Name = $"BatchDel2_{Guid.NewGuid():N}"
            };
            await db.Departments.AddRangeAsync(d1, d2);
            await db.SaveChangesAsync();

            var fresh1 = await db.Departments.AsNoTracking().FirstAsync(d => d.Id == d1.Id);
            var fresh2 = await db.Departments.AsNoTracking().FirstAsync(d => d.Id == d2.Id);

            d1Id = d1.Id;
            d2Id = d2.Id;
            t1 = ConcurrencyTokenHelper.ToHeader(fresh1.xmin);
            t2 = ConcurrencyTokenHelper.ToHeader(fresh2.xmin);
        });

        var request = new BatchDeleteDepartmentRequest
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
                .POSTAsync<BatchDeleteDepartmentEndpoint, BatchDeleteDepartmentRequest,
                    BatchOperationResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(2);
        res.Successful.Count.ShouldBe(2);

        var deleted1 = await FindEntityAsync<Department>(d1Id, true);
        deleted1?.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task BatchDeleteDepartment_Occupied_ReturnsPartialSuccess()
    {
        var emptyDeptId = Guid.Empty;
        var occupiedDeptId = Guid.Empty;
        var tEmpty = string.Empty;
        var tOccupied = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var emptyDept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = $"Empty_{Guid.NewGuid():N}"
            };
            var occupiedDept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId,
                Name = $"Occupied_{Guid.NewGuid():N}"
            };
            await db.Departments.AddRangeAsync(emptyDept, occupiedDept);
            await db.SaveChangesAsync();

            var userId = Guid.NewGuid();
            var user = new User
            {
                Id = userId, ClerkId = $"c_{userId:N}", Email = $"u_{userId:N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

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
                        DepartmentId = occupiedDept.Id
                    }
                ]
            };
            db.Employees.Add(emp);
            await db.SaveChangesAsync();

            var freshEmpty = await db.Departments.AsNoTracking().FirstAsync(d => d.Id == emptyDept.Id);
            var freshOcc = await db.Departments.AsNoTracking().FirstAsync(d => d.Id == occupiedDept.Id);

            emptyDeptId = emptyDept.Id;
            occupiedDeptId = occupiedDept.Id;
            tEmpty = ConcurrencyTokenHelper.ToHeader(freshEmpty.xmin);
            tOccupied = ConcurrencyTokenHelper.ToHeader(freshOcc.xmin);
        });

        var request = new BatchDeleteDepartmentRequest
        {
            Items =
            [
                new() { Id = emptyDeptId, IfMatch = tEmpty },
                new() { Id = occupiedDeptId, IfMatch = tOccupied }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<BatchDeleteDepartmentEndpoint, BatchDeleteDepartmentRequest,
                    BatchOperationResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(2);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(1);

        res.Successful.Any(s => s.Id == emptyDeptId).ShouldBeTrue();

        var occFailure = res.Failed.First(f => f.Index == 1);
        occFailure.Status.ShouldBe(409);
        occFailure.Errors["Employees"].ShouldContain("Active employees exist.");
    }

    [Fact]
    public async Task BatchDeleteDepartment_StaleIfMatch_ReturnsConcurrencyFailure()
    {
        var validDeptId = Guid.Empty;
        var staleDeptId = Guid.Empty;
        var tValid = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var validDept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = $"Valid_{Guid.NewGuid():N}"
            };
            var staleDept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = $"Stale_{Guid.NewGuid():N}"
            };
            await db.Departments.AddRangeAsync(validDept, staleDept);
            await db.SaveChangesAsync();

            var freshValid = await db.Departments.AsNoTracking().FirstAsync(d => d.Id == validDept.Id);
            validDeptId = validDept.Id;
            staleDeptId = staleDept.Id;
            tValid = ConcurrencyTokenHelper.ToHeader(freshValid.xmin);
        });

        var request = new BatchDeleteDepartmentRequest
        {
            Items =
            [
                new() { Id = validDeptId, IfMatch = tValid },
                new() { Id = staleDeptId, IfMatch = "\"999999\"" } // Modified by another user
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<BatchDeleteDepartmentEndpoint, BatchDeleteDepartmentRequest,
                    BatchOperationResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(2);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(1);

        var failItem = res.Failed.First(f => f.Index == 1);
        failItem.Status.ShouldBe(412);
    }
}