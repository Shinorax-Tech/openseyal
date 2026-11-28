using System.Net;
using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Identity.Profile;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Identity.Profile;

public class GetMeTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetMe_WithOrganizationAndRoles_ReturnsFullProfileAndPermissions()
    {
        var deptName = $"Dept_{Guid.NewGuid():N}";
        var desigTitle = $"Desig_{Guid.NewGuid():N}";
        var branchName = $"Branch_{Guid.NewGuid():N}";
        var shiftName = $"Shift_{Guid.NewGuid():N}";
        var wwpName = $"WWP_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.Id == DefaultUserId);
            user.FirstName = "John";
            user.LastName = "Doe";

            var branch = new Branch
                { OrganizationId = DefaultOrganizationId, Name = branchName, Code = $"B_{Guid.NewGuid():N}"[..10] };
            var dept = new Department { OrganizationId = DefaultOrganizationId, BranchId = branch.Id, Name = deptName };
            db.Branches.Add(branch);
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var desig = new Designation
                { OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = desigTitle };
            var shift = new Shift { OrganizationId = DefaultOrganizationId, Name = shiftName };
            var wwp = new WorkWeekProfile { OrganizationId = DefaultOrganizationId, Name = wwpName };

            db.Designations.Add(desig);
            db.Shifts.Add(shift);
            db.WorkWeekProfiles.Add(wwp);

            // Supervisor User + Employee
            var supUserId = Guid.NewGuid();
            var supUser = new User
            {
                Id = supUserId, ClerkId = $"c_{supUserId:N}", Email = "sup@test.com", FirstName = "Boss",
                LastName = "Man", OrganizationId = DefaultOrganizationId
            };
            var supEmp = new Employee
            {
                UserId = supUserId,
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
            db.Users.Add(supUser);
            db.Employees.Add(supEmp);

            await db.SaveChangesAsync();

            var emp = await db.Employees.Include(e => e.Assignments).FirstAsync(e => e.Id == DefaultEmployeeId);
            emp.Assignments.Single().DepartmentId = dept.Id;
            emp.Assignments.Single().DesignationId = desig.Id;
            emp.Assignments.Single().BranchId = branch.Id;
            emp.Assignments.Single().ShiftId = shift.Id;
            emp.Assignments.Single().WorkWeekProfileId = wwp.Id;
            emp.Supervisors.Add(new() { OrganizationId = DefaultOrganizationId, SupervisorId = supEmp.Id });
            emp.EmployeeCode = "EMP-ME-001";

            var contact = new Contact
            {
                OrganizationId = DefaultOrganizationId, UserId = DefaultUserId, Email = user.Email,
                Phone = "555-555-5555"
            };
            var image = new ProfileImage
                { UserId = DefaultUserId, Type = ImageType.User, ObjectKey = "public/users/me-avatar.png" };
            var bankDetail = new BankDetail
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, BankName = "My Bank",
                AccountNumber = "09876", BankRoutingCode = "MYBK0123456", NationalTaxId = "MYPAN1234Z"
            };
            db.Contacts.Add(contact);
            db.ProfileImages.Add(image);
            db.BankDetails.Add(bankDetail);

            await db.SaveChangesAsync();
        });

        var client = CreateClient();

        // Act
        var (rsp, res) = await client.GETAsync<GetMeEndpoint, MeResponse>();

        // Assert
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.UserId.ShouldBe(DefaultUserId);
        res.EmployeeId.ShouldBe(DefaultEmployeeId);
        res.OrganizationId.ShouldBe(DefaultOrganizationId);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        res.FirstName.ShouldBe("John");
        res.LastName.ShouldBe("Doe");

        // Assert Roles and Permissions were loaded dynamically from the DB
        res.Roles.ShouldContain(AppRoles.Admin);
        res.Permissions.ShouldNotBeEmpty();
        res.Scopes.Keys.ShouldBe(res.Permissions, true);

        foreach (var scope in res.Scopes.Values)
        {
            scope.IsGlobal.ShouldBeTrue();
            scope.BranchIds.ShouldBeEmpty();
            scope.DepartmentIds.ShouldBeEmpty();
            scope.DirectReportsOnly.ShouldBeFalse();
        }

        // Enriched Employee Data
        res.DepartmentName.ShouldBe(deptName);
        res.DesignationTitle.ShouldBe(desigTitle);
        res.BranchName.ShouldBe(branchName);
        res.ShiftName.ShouldBe(shiftName);
        res.WorkWeekProfileName.ShouldBe(wwpName);
        res.Supervisors.Single().Name.ShouldBe("Boss Man");
        res.Status.ShouldBe("Active");
        res.EmployeeCode.ShouldBe("EMP-ME-001");

        res.Contact.ShouldNotBeNull();
        res.Contact.Phone.ShouldBe("555-555-5555");
        res.ProfileImageUrl.ShouldEndWith("public/users/me-avatar.png");

        res.BankDetail.ShouldNotBeNull();
        res.BankDetail.BankName.ShouldBe("My Bank");
        res.BankDetail.AccountNumber.ShouldBe("09876");
    }

    [Fact]
    public async Task GetMe_UserWithoutEmployee_ReturnsBasicProfile()
    {
        var userId = Guid.NewGuid();
        var userEmail = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                Id = userId, ClerkId = $"c_{userId:N}", Email = $"new_me_{userId:N}@test.com",
                FirstName = "Jane", LastName = "Smith", OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();
            userEmail = user.Email;
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-UserId", userId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", "none");
        });

        // Act
        var (rsp, res) = await client.GETAsync<GetMeEndpoint, MeResponse>();

        // Assert
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.UserId.ShouldBe(userId);
        res.FirstName.ShouldBe("Jane");
        res.LastName.ShouldBe("Smith");
        res.Email.ShouldBe(userEmail);

        res.OrganizationId.ShouldBe(DefaultOrganizationId);
        res.EmployeeId.ShouldBeNull();
        res.EmployeeCode.ShouldBeNull();
        res.Roles.ShouldBeEmpty();
        res.Permissions.ShouldBeEmpty();
        res.Scopes.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetMe_WithScopedGrants_ReturnsMergedScopesPerPermission()
    {
        var departmentId = Guid.NewGuid();
        var departmentBranchId = Guid.NewGuid();
        await ExecuteDbContextAsync(async db =>
        {
            db.UserRoles.RemoveRange(await db.UserRoles.Where(r => r.UserId == DefaultUserId).ToListAsync());
            db.Branches.Add(
                new()
                {
                    Id = departmentBranchId, OrganizationId = DefaultOrganizationId, Name = "Department branch",
                    Code = "DEPT"
                });
            db.Departments.Add(
                new()
                {
                    Id = departmentId, OrganizationId = DefaultOrganizationId, BranchId = departmentBranchId,
                    Name = "Scoped department"
                });
            var branchRole = new Role
            {
                OrganizationId = DefaultOrganizationId, Name = "Scoped reader",
                Permissions = [new() { PermissionName = AppPermissions.EmployeesRead }]
            };
            var departmentRole = new Role
            {
                OrganizationId = DefaultOrganizationId, Name = "Scoped manager",
                Permissions =
                [
                    new() { PermissionName = AppPermissions.EmployeesRead },
                    new() { PermissionName = AppPermissions.EmployeesManage }
                ]
            };
            db.Roles.AddRange(branchRole, departmentRole);
            db.UserRoles.AddRange(
                new UserRole
                {
                    OrganizationId = DefaultOrganizationId, UserId = DefaultUserId, Role = branchRole,
                    BranchId = DefaultBranchId
                },
                new UserRole
                {
                    OrganizationId = DefaultOrganizationId, UserId = DefaultUserId, Role = departmentRole,
                    BranchId = departmentBranchId, DepartmentId = departmentId
                },
                new UserRole
                {
                    OrganizationId = DefaultOrganizationId, UserId = DefaultUserId, Role = branchRole,
                    DirectReportsOnly = true
                });
            await db.SaveChangesAsync();
        });

        var (rsp, res) = await CreateClient().GETAsync<GetMeEndpoint, MeResponse>();

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.Permissions.ShouldBe([AppPermissions.EmployeesRead, AppPermissions.EmployeesManage], true);
        res.Scopes.Keys.ShouldBe(res.Permissions, true);
        var read = res.Scopes[AppPermissions.EmployeesRead];
        read.IsGlobal.ShouldBeFalse();
        read.BranchIds.ShouldBe([DefaultBranchId]);
        read.DepartmentIds.ShouldBe([departmentId]);
        read.DirectReportsOnly.ShouldBeTrue();
        var manage = res.Scopes[AppPermissions.EmployeesManage];
        manage.IsGlobal.ShouldBeFalse();
        manage.BranchIds.ShouldBeEmpty();
        manage.DepartmentIds.ShouldBe([departmentId]);
        manage.DirectReportsOnly.ShouldBeFalse();

        using var json = JsonDocument.Parse(await rsp.Content.ReadAsStringAsync());
        var scopeJson = json.RootElement.GetProperty("scopes").GetProperty(AppPermissions.EmployeesRead);
        scopeJson.GetProperty("isGlobal").GetBoolean().ShouldBeFalse();
        scopeJson.GetProperty("branchIds")[0].GetGuid().ShouldBe(DefaultBranchId);
        scopeJson.GetProperty("departmentIds")[0].GetGuid().ShouldBe(departmentId);
        scopeJson.GetProperty("directReportsOnly").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task GetMe_WithOrganizationWithoutGrants_ReturnsEmptyPermissionsAndScopes()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.UserRoles.RemoveRange(await db.UserRoles.Where(r => r.UserId == DefaultUserId).ToListAsync());
            await db.SaveChangesAsync();
        });

        var (rsp, res) = await CreateClient().GETAsync<GetMeEndpoint, MeResponse>();

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.Permissions.ShouldBeEmpty();
        res.Scopes.ShouldBeEmpty();
    }
}