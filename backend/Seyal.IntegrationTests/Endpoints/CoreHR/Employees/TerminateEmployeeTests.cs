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

public class TerminateEmployeeTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task TerminateEmployee_ValidRequest_Succeeds()
    {
        var empId = Guid.Empty;
        var ifMatch = string.Empty;
        var exitDate = DateOnly.FromDateTime(DateTime.UtcNow);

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

            var freshEmp = await db.Employees.AsNoTracking().FirstAsync(e => e.Id == emp.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshEmp.xmin);
            empId = emp.Id;
        });

        var req = new TerminateEmployeeRequest
        {
            Id = empId,
            SeparationType = SeparationType.Resignation,
            NoticeDate = exitDate.AddDays(-14),
            LastWorkingDay = exitDate,
            Reason = "Pursuing other opportunities"
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, res) =
            await client.POSTAsync<TerminateEmployeeEndpoint, TerminateEmployeeRequest, EmployeeResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.Id.ShouldBe(req.Id);
        res.SeparationDetails.ShouldNotBeNull();
        res.SeparationDetails.SeparationType.ShouldBe(SeparationType.Resignation);
        res.SeparationDetails.LastWorkingDay.ShouldBe(exitDate);
        res.SeparationDetails.Reason.ShouldBe("Pursuing other opportunities");
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag.ShouldNotBeNull();

        var updatedEmp =
            await ExecuteDbContextAsync(async db => await db.Employees.AsNoTracking().FirstAsync(e => e.Id == empId));
        updatedEmp.Status.ShouldBe(EmployeeStatus.Separated);
        updatedEmp.ExitDate.ShouldBe(exitDate);

        var separation = await ExecuteDbContextAsync(async db =>
                             await db.EmployeeSeparations.AsNoTracking()
                                     .FirstOrDefaultAsync(s => s.EmployeeId == empId));
        separation.ShouldNotBeNull();
        separation.SeparationType.ShouldBe(SeparationType.Resignation);
        separation.LastWorkingDay.ShouldBe(exitDate);
        separation.Reason.ShouldBe("Pursuing other opportunities");
    }

    [Fact]
    public async Task TerminateEmployee_InvalidIfMatch_ReturnsPreconditionFailed()
    {
        var empId = Guid.Empty;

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
        });

        var invalidIfMatch = ConcurrencyTokenHelper.ToHeader(999999);

        var req = new TerminateEmployeeRequest
        {
            Id = empId,
            SeparationType = SeparationType.Termination,
            LastWorkingDay = DateOnly.FromDateTime(DateTime.UtcNow)
        };

        var client = CreateIdempotentClient(invalidIfMatch);

        var (rsp, _) = await client.POSTAsync<TerminateEmployeeEndpoint, TerminateEmployeeRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task TerminateEmployee_FutureLwd_DoesNotSetSeparatedStatus()
    {
        var empId = Guid.Empty;
        var ifMatch = string.Empty;
        var exitDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(14); // Future date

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

            var freshEmp = await db.Employees.AsNoTracking().FirstAsync(e => e.Id == emp.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshEmp.xmin);
            empId = emp.Id;
        });

        var req = new TerminateEmployeeRequest
        {
            Id = empId,
            SeparationType = SeparationType.Resignation,
            NoticeDate = DateOnly.FromDateTime(DateTime.UtcNow),
            LastWorkingDay = exitDate,
            Reason = "Future resignation"
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, res) =
            await client.POSTAsync<TerminateEmployeeEndpoint, TerminateEmployeeRequest, EmployeeResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.Id.ShouldBe(req.Id);
        res.SeparationDetails.ShouldNotBeNull();
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag.ShouldNotBeNull();

        var updatedEmp =
            await ExecuteDbContextAsync(async db => await db.Employees.AsNoTracking().FirstAsync(e => e.Id == empId));
        updatedEmp.Status.ShouldBe(EmployeeStatus.Active); // Status should remain Active
        updatedEmp.ExitDate.ShouldBe(exitDate);

        var separation = await ExecuteDbContextAsync(async db =>
                             await db.EmployeeSeparations.AsNoTracking()
                                     .FirstOrDefaultAsync(s => s.EmployeeId == empId));
        separation.ShouldNotBeNull();
        separation.LastWorkingDay.ShouldBe(exitDate);
    }

    [Fact]
    public async Task TerminateEmployee_WithRolesAndProfileImage_ReturnsPopulatedRolesAndProfileImageUrl()
    {
        var empId = Guid.Empty;
        var ifMatch = string.Empty;
        var exitDate = DateOnly.FromDateTime(DateTime.UtcNow);
        const string avatarKey = "public/employees/test-avatar.png";

        await ExecuteDbContextAsync(async db =>
        {
            var role = new Role { OrganizationId = DefaultOrganizationId, Name = $"TermRole_{Guid.NewGuid():N}" };
            db.Roles.Add(role);

            var userId = Guid.NewGuid();
            var user = new User
            {
                Id = userId, ClerkId = $"c_{userId:N}", Email = $"u_{userId:N}@test.com",
                OrganizationId = DefaultOrganizationId,
                FirstName = "Jane", LastName = "Doe"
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

            var userRole = new UserRole { UserId = userId, RoleId = role.Id, OrganizationId = DefaultOrganizationId };
            db.UserRoles.Add(userRole);

            var profileImage = new ProfileImage
                { EmployeeId = emp.Id, Type = ImageType.Employee, ObjectKey = avatarKey };
            db.ProfileImages.Add(profileImage);

            await db.SaveChangesAsync();

            var freshEmp = await db.Employees.AsNoTracking().FirstAsync(e => e.Id == emp.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshEmp.xmin);
            empId = emp.Id;
        });

        var req = new TerminateEmployeeRequest
        {
            Id = empId,
            SeparationType = SeparationType.Resignation,
            NoticeDate = exitDate.AddDays(-14),
            LastWorkingDay = exitDate,
            Reason = "Moving on"
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, res) =
            await client.POSTAsync<TerminateEmployeeEndpoint, TerminateEmployeeRequest, EmployeeResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.Id.ShouldBe(empId);
        res.FirstName.ShouldBe("Jane");
        res.LastName.ShouldBe("Doe");
        res.Roles.ShouldContain(r => r.StartsWith("TermRole_"));
        res.ProfileImageUrl.ShouldEndWith(avatarKey);
        res.SeparationDetails.ShouldNotBeNull();
        res.SeparationDetails.Reason.ShouldBe("Moving on");
    }
}