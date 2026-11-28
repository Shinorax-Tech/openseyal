using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.Employees;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Employees;

public class UpdateEmployeeRolesTests(SeyalAppFixture app) : RoleGrantTestBase(app)
{
    [Theory, InlineData(false), InlineData(true)]
    public async Task GrantCapabilities_AgreeWithReplacementPreservingProtectedGrants(bool roundTripProtected)
    {
        var data = await SeedGrantsAsync();
        var client = DelegateClient(data.Department.Id);
        var (_, before) =
            await client.GETAsync<GetEmployeeEndpoint, GetEmployeeRequest, EmployeeResponse>(
                new() { Id = data.Employee.Id });
        var protectedGrants = before.RoleAssignments.Where(r => !r.CanDelete).ToList();
        var request = new UpdateEmployeeRolesRequest
        {
            Id = data.Employee.Id,
            IfMatch = ConcurrencyTokenHelper.ToHeader(before.ConcurrencyToken),
            Assignments = roundTripProtected
                              ? protectedGrants.Select(r => new RoleAssignmentInput(
                                  r.RoleId,
                                  r.BranchId,
                                  r.DepartmentId,
                                  r.DirectReportsOnly)).ToList()
                              : []
        };
        var (rsp, after) =
            await client.PATCHAsync<UpdateEmployeeRolesEndpoint, UpdateEmployeeRolesRequest, EmployeeResponse>(request);
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        after.RoleAssignments.Select(r => r.Id).Order().ShouldBe(protectedGrants.Select(r => r.Id).Order());

        foreach (var grant in after.RoleAssignments)
        {
            grant.CanEdit.ShouldBeFalse();
            grant.CanDelete.ShouldBeFalse();
            grant.EditDenialReason.ShouldBe(ExpectedDenial(grant.RoleName));
            grant.DeleteDenialReason.ShouldBe(grant.EditDenialReason);
        }
        var stored = await ExecuteDbContextAsync(db
                         => db.UserRoles.AsNoTracking().Where(g => g.UserId == data.Employee.UserId).Select(g => g.Id)
                              .ToListAsync());
        stored.Order().ShouldBe(protectedGrants.Select(r => r.Id).Order());
    }

    [Fact]
    public async Task UpdateEmployeeRoles_ValidRequest_ReplacesRolesAndBumpsConcurrency()
    {
        var userId = Guid.NewGuid();
        var empId = Guid.Empty;
        var r1Id = Guid.Empty;
        var r2Id = Guid.Empty;
        var r3Id = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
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
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(emp);

            var r1 = new Role { OrganizationId = DefaultOrganizationId, Name = $"R1_{Guid.NewGuid():N}" };
            var r2 = new Role { OrganizationId = DefaultOrganizationId, Name = $"R2_{Guid.NewGuid():N}" };
            var r3 = new Role { OrganizationId = DefaultOrganizationId, Name = $"R3_{Guid.NewGuid():N}" };
            await db.Roles.AddRangeAsync(r1, r2, r3);
            await db.SaveChangesAsync();

            // Assign R1 initially
            db.UserRoles.Add(new() { UserId = userId, RoleId = r1.Id, OrganizationId = DefaultOrganizationId });
            await db.SaveChangesAsync();

            var freshEmp = await db.Employees.AsNoTracking().FirstAsync(e => e.Id == emp.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshEmp.xmin);
            empId = emp.Id;
            r1Id = r1.Id;
            r2Id = r2.Id;
            r3Id = r3.Id;
        });

        // Replace R1 with [R2, R3]
        var req = new UpdateEmployeeRolesRequest
        {
            Id = empId,
            Assignments = [new(r2Id, null), new(r3Id, null)]
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, res) =
            await client.PATCHAsync<UpdateEmployeeRolesEndpoint, UpdateEmployeeRolesRequest, EmployeeResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.Id.ShouldBe(req.Id);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        res.Email.ShouldBe($"u_{userId:N}@test.com");
        res.Roles.Count.ShouldBe(2);
        rsp.Headers.ETag.ShouldNotBeNull();

        // Verify DB State
        var updatedEmp =
            await ExecuteDbContextAsync(async db => await db.Employees.AsNoTracking().FirstAsync(e => e.Id == empId));
        updatedEmp.xmin.ShouldNotBe((uint)0);

        var activeRoles = await ExecuteDbContextAsync(async db =>
                              await db.UserRoles.Where(ur => ur.UserId == userId).ToListAsync());
        activeRoles.Select(ur => ur.RoleId).ShouldNotContain(r1Id);
        activeRoles.Select(ur => ur.RoleId).ShouldContain(r2Id);
        activeRoles.Select(ur => ur.RoleId).ShouldContain(r3Id);
        activeRoles.Count.ShouldBe(2);
        activeRoles.ShouldAllBe(ur => ur.OrganizationId == DefaultOrganizationId);

        var softDeleted = await ExecuteDbContextAsync(async db => await db.UserRoles.IgnoreQueryFilters().AsNoTracking()
                                                                          .FirstOrDefaultAsync(ur
                                                                              => ur.UserId == userId &&
                                                                                  ur.RoleId == r1Id));
        softDeleted.ShouldNotBeNull();
        softDeleted.DeletedAt.ShouldNotBeNull(); // R1 was safely soft-deleted
    }

    [Fact]
    public async Task UpdateEmployeeRoles_RestoreSoftDeletedRole_Succeeds()
    {
        var userId = Guid.NewGuid();
        var empId = Guid.Empty;
        var roleId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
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
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(emp);

            var role = new Role { OrganizationId = DefaultOrganizationId, Name = $"SoftDelRole_{Guid.NewGuid():N}" };
            db.Roles.Add(role);
            await db.SaveChangesAsync();

            // Seed a soft-deleted UserRole
            db.UserRoles.Add(
                new()
                {
                    UserId = userId, RoleId = role.Id, OrganizationId = DefaultOrganizationId,
                    DeletedAt = DateTime.UtcNow
                });
            await db.SaveChangesAsync();

            var freshEmp = await db.Employees.AsNoTracking().FirstAsync(e => e.Id == emp.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshEmp.xmin);
            empId = emp.Id;
            roleId = role.Id;
        });

        var req = new UpdateEmployeeRolesRequest
        {
            Id = empId,
            Assignments = [new(roleId, null)]
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, res) =
            await client.PATCHAsync<UpdateEmployeeRolesEndpoint, UpdateEmployeeRolesRequest, EmployeeResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();

        var activeRoles =
            await ExecuteDbContextAsync(async db => await db.UserRoles.Where(ur => ur.UserId == userId).ToListAsync());
        activeRoles.Count.ShouldBe(1);
        activeRoles.First().RoleId.ShouldBe(roleId); // Restored successfully
    }

    [Fact]
    public async Task UpdateEmployeeRoles_RemoveLastAdmin_ReturnsConflict()
    {
        var organizationId = DefaultOrganizationId;
        var ownerId = DefaultUserId;
        var ownerEmployeeId = DefaultEmployeeId;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(
            async db =>
            {
                var freshEmp = await db.Employees.AsNoTracking().FirstAsync(e => e.Id == ownerEmployeeId);
                ifMatch = ConcurrencyTokenHelper.ToHeader(freshEmp.xmin);
            },
            organizationId);

        // Attempt to remove all roles (stripping Admin)
        var req = new UpdateEmployeeRolesRequest
        {
            Id = ownerEmployeeId,
            Assignments = []
        };

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-UserId", ownerId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OrganizationId", organizationId.ToString());
            c.DefaultRequestHeaders.TryAddWithoutValidation("If-Match", ifMatch);
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });

        var (rsp, _) =
            await client.PATCHAsync<UpdateEmployeeRolesEndpoint, UpdateEmployeeRolesRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Cannot remove the last active global Admin.");
    }

    [Fact]
    public async Task UpdateEmployeeRoles_InvalidRole_ReturnsBadRequest()
    {
        var empId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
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
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(emp);
            await db.SaveChangesAsync();

            var freshEmp = await db.Employees.AsNoTracking().FirstAsync(e => e.Id == emp.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshEmp.xmin);
            empId = emp.Id;
        });

        var req = new UpdateEmployeeRolesRequest
        {
            Id = empId,
            Assignments = [new(Guid.NewGuid(), null)] // Fake Role
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, _) =
            await client.PATCHAsync<UpdateEmployeeRolesEndpoint, UpdateEmployeeRolesRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("One or more roles are invalid.");
    }

    [Fact]
    public async Task UpdateEmployeeRoles_ConcurrencyMismatch_ReturnsPreconditionFailed()
    {
        var empId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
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
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(emp);
            await db.SaveChangesAsync();
            empId = emp.Id;
        });

        var invalidIfMatch = ConcurrencyTokenHelper.ToHeader(999999);

        var req = new UpdateEmployeeRolesRequest
        {
            Id = empId,
            Assignments = []
        };

        var client = CreateIdempotentClient(invalidIfMatch);

        var (rsp, _) =
            await client.PATCHAsync<UpdateEmployeeRolesEndpoint, UpdateEmployeeRolesRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }
}