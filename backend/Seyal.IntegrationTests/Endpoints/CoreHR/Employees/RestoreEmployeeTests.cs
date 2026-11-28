using System.Net;
using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Employees;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Employees;

public class RestoreEmployeeTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task RestoreEmployee_TerminatedEmployee_Succeeds()
    {
        var empId = Guid.Empty;
        var empToken = string.Empty;
        var separationId = Guid.Empty;
        var userId = Guid.NewGuid();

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
                Status = EmployeeStatus.Separated,
                ExitDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-10)),
                DeletedAt = DateTime.UtcNow,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(emp);

            var separation = new EmployeeSeparation
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = emp.Id,
                SeparationType = SeparationType.Resignation,
                LastWorkingDay = emp.ExitDate.Value
            };
            db.EmployeeSeparations.Add(separation);
            await db.SaveChangesAsync();

            empId = emp.Id;
            empToken = emp.xmin.ToString();
            separationId = separation.Id;
        });

        var req = new RestoreEmployeeRequest { Id = empId };
        var client = CreateIdempotentClient(empToken);

        var (rsp, res) = await client.POSTAsync<RestoreEmployeeEndpoint, RestoreEmployeeRequest, EmployeeResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(empId);
        res.Email.ShouldBe($"u_{userId:N}@test.com");
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag.ShouldNotBeNull();

        var restoredEmp =
            await ExecuteDbContextAsync(async db => await db.Employees.AsNoTracking().FirstAsync(e => e.Id == empId));
        restoredEmp.Status.ShouldBe(EmployeeStatus.Active);
        restoredEmp.ExitDate.ShouldBeNull();
        restoredEmp.DeletedAt.ShouldBeNull();

        var restoredSep = await ExecuteDbContextAsync(async db => await db.EmployeeSeparations.IgnoreQueryFilters()
                                                                          .AsNoTracking()
                                                                          .FirstOrDefaultAsync(s
                                                                              => s.Id == separationId));
        restoredSep.ShouldNotBeNull();
        restoredSep.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task RestoreEmployee_AlreadyActive_ReturnsBadRequest()
    {
        var empId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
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
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(emp);
            await db.SaveChangesAsync();
            empId = emp.Id;
            token = emp.xmin.ToString();
        });

        var req = new RestoreEmployeeRequest { Id = empId };
        var client = CreateIdempotentClient(token);

        var (rsp, _) = await client.POSTAsync<RestoreEmployeeEndpoint, RestoreEmployeeRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("This employee is not currently separated.");
    }

    [Fact]
    public async Task RestoreEmployee_OutsideBranchScope_ReturnsNotFound()
    {
        var empId = Guid.Empty;
        var empToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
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
                Status = EmployeeStatus.Separated,
                ExitDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-5)),
                DeletedAt = DateTime.UtcNow,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(emp);

            var separation = new EmployeeSeparation
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = emp.Id,
                SeparationType = SeparationType.Resignation,
                LastWorkingDay = emp.ExitDate.Value
            };
            db.EmployeeSeparations.Add(separation);
            await db.SaveChangesAsync();
            empId = emp.Id;
            empToken = emp.xmin.ToString();
        });

        var req = new RestoreEmployeeRequest { Id = empId };
        using var client = CreateIdempotentClient(empToken);
        client.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.EmployeesManage);
        client.DefaultRequestHeaders.Add(
            "X-Test-PermissionScopes",
            JsonSerializer.Serialize(
                new[] { new PermissionScopeClaim(AppPermissions.EmployeesManage, false, [Guid.NewGuid()]) }));

        var (rsp, _) = await client.POSTAsync<RestoreEmployeeEndpoint, RestoreEmployeeRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task RestoreEmployee_CodeTakenByAnotherActiveEmployee_ReturnsConflict()
    {
        var separatedEmpId = Guid.Empty;
        var conflictCode = "COLLISION-999";
        var separatedToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var u1 = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c1_{Guid.NewGuid():N}", Email = $"u1_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            var u2 = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c2_{Guid.NewGuid():N}", Email = $"u2_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.AddRange(u1, u2);

            // Separated employee with code
            var sepEmp = new Employee
            {
                UserId = u1.Id,
                OrganizationId = DefaultOrganizationId,
                EmployeeCode = conflictCode,
                Status = EmployeeStatus.Separated,
                ExitDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-10)),
                DeletedAt = DateTime.UtcNow,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(sepEmp);

            var separation = new EmployeeSeparation
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = sepEmp.Id,
                SeparationType = SeparationType.Resignation,
                LastWorkingDay = sepEmp.ExitDate.Value
            };
            db.EmployeeSeparations.Add(separation);

            // Active employee currently possessing the same code
            var activeEmp = new Employee
            {
                UserId = u2.Id,
                OrganizationId = DefaultOrganizationId,
                EmployeeCode = conflictCode,
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(activeEmp);

            await db.SaveChangesAsync();
            separatedEmpId = sepEmp.Id;
            separatedToken = sepEmp.xmin.ToString();
        });

        var req = new RestoreEmployeeRequest { Id = separatedEmpId };
        var client = CreateIdempotentClient(separatedToken);

        var (rsp, _) = await client.POSTAsync<RestoreEmployeeEndpoint, RestoreEmployeeRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain(
            $"Cannot restore this employee because their EmployeeCode '{conflictCode}' is currently assigned to another active employee.");
    }
}