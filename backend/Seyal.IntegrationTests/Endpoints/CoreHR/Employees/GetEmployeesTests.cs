using System.Net;
using System.Text.Json;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;
using Seyal.Features.Common.Schema;
using Seyal.Features.CoreHR.Employees;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Employees;

public class GetEmployeesTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private async Task<(Guid RoleId, Guid[] Employees)> SeedRoleAssigneesAsync()
        => await ExecuteDbContextAsync(async db =>
        {
            var role = new Role
                { OrganizationId = DefaultOrganizationId, Name = "Lookup role", IsScopedAssignable = true };
            var department = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Lookup department" };
            db.Roles.Add(role);
            db.Departments.Add(department);
            var employees = Enumerable.Range(0, 6).Select(i => new Employee
            {
                OrganizationId = DefaultOrganizationId,
                JoinedAt = new(2020, 1, 1),
                User = new()
                {
                    OrganizationId = DefaultOrganizationId, ClerkId = Guid.NewGuid().ToString(),
                    Email = $"{Guid.NewGuid()}@test.com", FirstName = $"Assignee{i}"
                },
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = new(2020, 1, 1),
                        BranchId = DefaultBranchId
                    }
                ]
            }).ToArray();
            db.Employees.AddRange(employees);
            await db.SaveChangesAsync();
            var grants = Enumerable.Range(0, 5).Select(i => new UserRole
            {
                OrganizationId = DefaultOrganizationId, UserId = employees[i].UserId, RoleId = role.Id,
                BranchId = i is 1 or 2 ? DefaultBranchId : null,
                DepartmentId = i == 2 ? department.Id : null, DirectReportsOnly = i == 3
            }).ToArray();
            db.UserRoles.AddRange(grants);

            // Multiple scopes for one user must still yield one employee.
            db.UserRoles.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, UserId = employees[0].UserId,
                    RoleId = role.Id, BranchId = DefaultBranchId
                });
            await db.SaveChangesAsync();
            db.UserRoles.Remove(grants[4]);
            db.Employees.Remove(employees[3]);
            await db.SaveChangesAsync();

            return (role.Id, employees.Select(e => e.Id).ToArray());
        });

    [Fact]
    public async Task GetEmployees_RoleId_MatchesActiveGrantsAcrossScopesWithoutDuplicates()
    {
        var (roleId, ids) = await SeedRoleAssigneesAsync();
        var (rsp, res) = await CreateClient()
                             .GETAsync<GetEmployeesEndpoint, GetEmployeesRequest, Paging<EmployeeResponse>>(
                                 new() { RoleId = roleId, OrderBy = "FirstName", PageSize = 2 });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.Count.ShouldBe(3);
        res.Data.Select(e => e.Id).ShouldBe([ids[0], ids[1]]);
        var (_, page2) = await CreateClient()
                             .GETAsync<GetEmployeesEndpoint, GetEmployeesRequest, Paging<EmployeeResponse>>(
                                 new() { RoleId = roleId, OrderBy = "FirstName", PageSize = 2, Page = 2 });
        page2.Count.ShouldBe(3);
        page2.Data.Select(e => e.Id).ShouldBe([ids[2]]);

        var (_, archived) = await CreateClient()
                                .GETAsync<GetEmployeesEndpoint, GetEmployeesRequest, Paging<EmployeeResponse>>(
                                    new() { RoleId = roleId, IncludeDeleted = true, OrderBy = "FirstName" });
        archived.Count.ShouldBe(4);
        archived.Data.Select(e => e.Id).ShouldBe(ids.Take(4));

        await ExecuteDbContextAsync(async db =>
        {
            db.Roles.Remove(await db.Roles.SingleAsync(r => r.Id == roleId));
            await db.SaveChangesAsync();
        });
        var (_, removedRole) = await CreateClient()
                                   .GETAsync<GetEmployeesEndpoint, GetEmployeesRequest, Paging<EmployeeResponse>>(
                                       new() { RoleId = roleId, IncludeDeleted = true });
        removedRole.Count.ShouldBe(0);
    }

    private async Task<(Guid DefaultPolicy, Guid OverridePolicy, Guid[] Employees)> SeedPolicyCoverageAsync()
        => await ExecuteDbContextAsync(async db =>
        {
            var today = DateOnly.FromDateTime(App.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime);
            var branches = Enumerable.Range(0, 3).Select(i => new Branch
                { OrganizationId = DefaultOrganizationId, Name = $"Coverage{i}", Code = $"COV{i}" }).ToArray();
            db.Branches.AddRange(branches);
            var policies = new[]
            {
                new LeavePolicy { OrganizationId = DefaultOrganizationId, Type = LeavePolicyType.Casual },
                new LeavePolicy
                {
                    OrganizationId = DefaultOrganizationId, Type = LeavePolicyType.Casual, BranchId = branches[0].Id
                },
                new LeavePolicy
                    { OrganizationId = DefaultOrganizationId, Type = LeavePolicyType.Sick, BranchId = branches[1].Id },
                new LeavePolicy
                    { OrganizationId = DefaultOrganizationId, Type = LeavePolicyType.Casual, BranchId = branches[2].Id }
            };
            db.LeavePolicies.AddRange(policies);
            var employees = Enumerable.Range(0, 8).Select(i => new Employee
            {
                OrganizationId = DefaultOrganizationId,
                JoinedAt = i == 4 ? today.AddYears(1) : new(2020, 1, 1),
                Status = i == 5 ? EmployeeStatus.Inactive : EmployeeStatus.Active,
                User = new()
                {
                    OrganizationId = DefaultOrganizationId, ClerkId = Guid.NewGuid().ToString(),
                    Email = $"{Guid.NewGuid()}@test.com", FirstName = $"Covered{i}"
                },
                Assignments = i == 6
                                  ? []
                                  :
                                  [
                                      new()
                                      {
                                          OrganizationId = DefaultOrganizationId,
                                          EffectiveFrom = i == 4 ? today.AddYears(1) : new(2020, 1, 1),
                                          BranchId = i is >= 1 and <= 3 ? branches[i - 1].Id : DefaultBranchId
                                      }
                                  ]
            }).ToArray();
            db.Employees.AddRange(employees);
            await db.SaveChangesAsync();

            // A scheduled transfer must not change today's coverage.
            employees[7].Assignments.Single().EffectiveTo = today.AddYears(1);
            db.EmployeeAssignments.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = employees[7].Id,
                    BranchId = branches[0].Id, EffectiveFrom = today.AddYears(1)
                });
            db.LeavePolicies.Remove(policies[3]);
            await db.SaveChangesAsync();

            return (policies[0].Id, policies[1].Id, employees.Select(e => e.Id).ToArray());
        });

    [Theory, InlineData(false), InlineData(true)]
    public async Task GetEmployees_LeavePolicyId_ResolvesCurrentCoverageAfterOverrides(bool includeDeleted)
    {
        var (policyId, overrideId, ids) = await SeedPolicyCoverageAsync();
        var (rsp, res) = await CreateClient()
                             .GETAsync<GetEmployeesEndpoint, GetEmployeesRequest, Paging<EmployeeResponse>>(
                                 new()
                                 {
                                     LeavePolicyId = policyId, IncludeDeleted = includeDeleted, OrderBy = "FirstName",
                                     PageSize = 20
                                 });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.Count.ShouldBe(6);
        res.Data.Select(e => e.Id).Order()
           .ShouldBe(new[] { DefaultEmployeeId, ids[0], ids[2], ids[3], ids[4], ids[7] }.Order());
        var (overrideRsp, branchRes) = await CreateClient()
                                           .GETAsync<GetEmployeesEndpoint, GetEmployeesRequest,
                                               Paging<EmployeeResponse>>(
                                               new() { LeavePolicyId = overrideId, IncludeDeleted = includeDeleted });
        overrideRsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        branchRes.Count.ShouldBe(1);
        branchRes.Data.Single().Id.ShouldBe(ids[1]);

        await ExecuteDbContextAsync(async db =>
        {
            db.LeavePolicies.Remove(await db.LeavePolicies.SingleAsync(p => p.Id == overrideId));
            await db.SaveChangesAsync();
        });
        var (_, removed) = await CreateClient()
                               .GETAsync<GetEmployeesEndpoint, GetEmployeesRequest, Paging<EmployeeResponse>>(
                                   new() { LeavePolicyId = overrideId, IncludeDeleted = true });
        removed.Count.ShouldBe(0);
        var (_, fallback) = await CreateClient()
                                .GETAsync<GetEmployeesEndpoint, GetEmployeesRequest, Paging<EmployeeResponse>>(
                                    new() { LeavePolicyId = policyId, Filter = "FirstName=Covered1" });
        fallback.Count.ShouldBe(1);
        fallback.Data.Single().Id.ShouldBe(ids[1]);
    }

    [Fact]
    public async Task GetEmployees_LookupFilters_ComposeAndPreservePermissions()
    {
        var (roleId, ids) = await SeedRoleAssigneesAsync();
        var (policyId, overrideId, _) = await SeedPolicyCoverageAsync();
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.EmployeesRead);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[]
                        { new PermissionScopeClaim(AppPermissions.EmployeesRead, false, [DefaultBranchId]) }));
        });
        var (rsp, res) = await client.GETAsync<GetEmployeesEndpoint, GetEmployeesRequest, Paging<EmployeeResponse>>(
                             new() { RoleId = roleId, LeavePolicyId = policyId, Filter = "FirstName=Assignee1" });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.Count.ShouldBe(1);
        res.Data.Single().Id.ShouldBe(ids[1]);
        var (_, hiddenBranch) =
            await client.GETAsync<GetEmployeesEndpoint, GetEmployeesRequest, Paging<EmployeeResponse>>(
                new() { LeavePolicyId = overrideId });
        hiddenBranch.Count.ShouldBe(0);

        var denied = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"));
        var (deniedRsp, _) = await denied.GETAsync<GetEmployeesEndpoint, GetEmployeesRequest, object>(
                                 new() { RoleId = roleId, LeavePolicyId = policyId });
        deniedRsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task GetEmployees_EmptyLookupId_ReturnsBadRequest(bool role)
    {
        var (rsp, _) = await CreateClient().GETAsync<GetEmployeesEndpoint, GetEmployeesRequest, object>(
                           new() { RoleId = role ? Guid.Empty : null, LeavePolicyId = role ? null : Guid.Empty });
        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GetEmployees_UnknownLookupIds_ReturnEmptyLists()
    {
        foreach (var request in new GetEmployeesRequest[]
                     { new() { RoleId = Guid.NewGuid() }, new() { LeavePolicyId = Guid.NewGuid() } })
        {
            var (rsp, res) = await CreateClient()
                                 .GETAsync<GetEmployeesEndpoint, GetEmployeesRequest,
                                     Paging<EmployeeResponse>>(request);
            rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
            res.Count.ShouldBe(0);
            res.Data.ShouldBeEmpty();
        }
    }

    private async Task<Guid[]> SeedReporteesAsync()
        => await ExecuteDbContextAsync(async db =>
        {
            var otherBranch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Other", Code = "OTHER" };
            db.Branches.Add(otherBranch);
            var employees = Enumerable.Range(0, 6).Select(i => new Employee
            {
                OrganizationId = DefaultOrganizationId,
                JoinedAt = new(2020, 1, 1),
                User = new()
                {
                    ClerkId = Guid.NewGuid().ToString(), Email = $"{Guid.NewGuid()}@test.com",
                    OrganizationId = DefaultOrganizationId, FirstName = $"Report{i}"
                },
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = new(2020, 1, 1),
                        BranchId = i == 1 ? otherBranch.Id : DefaultBranchId
                    }
                ]
            }).ToArray();
            db.Employees.AddRange(employees);
            await db.SaveChangesAsync();

            // Primary, secondary, indirect, removed link, deleted reportee, unrelated.
            for (var i = 0; i < 5; i++)
            {
                db.EmployeeSupervisors.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EmployeeId = employees[i].Id,
                        SupervisorId = i == 2 ? employees[0].Id : DefaultEmployeeId,
                        Type = i == 1 ? SupervisorType.Secondary : SupervisorType.Primary
                    });
            }

            // A different primary supervisor must not make Report1 a primary report of the requested supervisor.
            db.EmployeeSupervisors.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = employees[1].Id,
                    SupervisorId = employees[5].Id, Type = SupervisorType.Primary
                });
            await db.SaveChangesAsync();
            db.EmployeeSupervisors.Remove(
                await db.EmployeeSupervisors.SingleAsync(s => s.EmployeeId == employees[3].Id));
            db.Employees.Remove(employees[4]);
            await db.SaveChangesAsync();

            return employees.Select(e => e.Id).ToArray();
        });

    [Theory, InlineData(null, 2), InlineData(SupervisorType.Primary, 1), InlineData(SupervisorType.Secondary, 1)]
    public async Task GetEmployees_SupervisorFilter_ReturnsOnlyMatchingDirectReportees(SupervisorType? type, int count)
    {
        var ids = await SeedReporteesAsync();
        var (rsp, res) = await CreateClient()
                             .GETAsync<GetEmployeesEndpoint, GetEmployeesRequest, Paging<EmployeeResponse>>(
                                 new()
                                 {
                                     SupervisorId = DefaultEmployeeId, SupervisorType = type, OrderBy = "FirstName",
                                     PageSize = 1
                                 });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.Count.ShouldBe(count);
        res.Data.Select(e => e.Id).ShouldBe([ids[type == SupervisorType.Secondary ? 1 : 0]]);

        if (type == null)
        {
            var (_, page2) = await CreateClient()
                                 .GETAsync<GetEmployeesEndpoint, GetEmployeesRequest, Paging<EmployeeResponse>>(
                                     new()
                                     {
                                         SupervisorId = DefaultEmployeeId, OrderBy = "FirstName", PageSize = 1, Page = 2
                                     });
            page2.Count.ShouldBe(2);
            page2.Data.Select(e => e.Id).ShouldBe([ids[1]]);
        }
    }

    [Fact]
    public async Task GetEmployees_SupervisorFilter_ComposesWithGridifyAndDeletedVisibility()
    {
        var ids = await SeedReporteesAsync();
        var (rsp, res) = await CreateClient()
                             .GETAsync<GetEmployeesEndpoint, GetEmployeesRequest, Paging<EmployeeResponse>>(
                                 new()
                                 {
                                     SupervisorId = DefaultEmployeeId, IncludeDeleted = true,
                                     Filter = "FirstName=Report4"
                                 });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.Count.ShouldBe(1);
        res.Data.Single().Id.ShouldBe(ids[4]);
        res.Data.Single().DeletedAt.ShouldNotBeNull();

        var (_, activeLinks) = await CreateClient()
                                   .GETAsync<GetEmployeesEndpoint, GetEmployeesRequest, Paging<EmployeeResponse>>(
                                       new()
                                       {
                                           SupervisorId = DefaultEmployeeId, IncludeDeleted = true,
                                           OrderBy = "FirstName"
                                       });
        activeLinks.Count.ShouldBe(3);
        activeLinks.Data.Select(e => e.Id).ShouldBe([ids[0], ids[1], ids[4]]);
    }

    [Fact]
    public async Task GetEmployees_SupervisorFilter_PreservesBranchScope()
    {
        var ids = await SeedReporteesAsync();
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.EmployeesRead);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[]
                        { new PermissionScopeClaim(AppPermissions.EmployeesRead, false, [DefaultBranchId]) }));
        });
        var (rsp, res) = await client.GETAsync<GetEmployeesEndpoint, GetEmployeesRequest, Paging<EmployeeResponse>>(
                             new() { SupervisorId = DefaultEmployeeId });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.Count.ShouldBe(1);
        res.Data.Select(e => e.Id).ShouldBe([ids[0]]);

        var deniedClient = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"));
        var (deniedRsp, _) = await deniedClient.GETAsync<GetEmployeesEndpoint, GetEmployeesRequest, object>(
                                 new() { SupervisorId = DefaultEmployeeId });
        deniedRsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory, InlineData(true, null), InlineData(false, SupervisorType.Primary), InlineData(false, (SupervisorType)99)]
    public async Task GetEmployees_InvalidSupervisorFilter_ReturnsBadRequest(bool emptyId, SupervisorType? type)
    {
        var (rsp, _) = await CreateClient().GETAsync<GetEmployeesEndpoint, GetEmployeesRequest, object>(
                           new() { SupervisorId = emptyId ? Guid.Empty : null, SupervisorType = type });
        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public void GetEmployees_QuerySchema_ExposesSupervisorParametersAndRelationshipTypes()
    {
        var schema = JsonSerializer.SerializeToElement(SchemaRegistry.AllSchemas["EmployeesQuery"]);
        schema.GetProperty("Operations").EnumerateArray().Select(e => e.GetString()).ShouldBe(["GET"]);
        var fields = schema.GetProperty("Fields");
        fields.GetProperty("supervisorId").GetProperty("Type").GetString().ShouldBe("uuid");

        foreach (var name in new[] { "roleId", "leavePolicyId" })
        {
            fields.GetProperty(name).GetProperty("Type").GetString().ShouldBe("uuid");
            fields.GetProperty(name).GetProperty("Filterable").GetBoolean().ShouldBeFalse();
            fields.GetProperty(name).GetProperty("Sortable").GetBoolean().ShouldBeFalse();
        }
        var type = fields.GetProperty("supervisorType");
        type.GetProperty("Options").EnumerateArray().Select(e => e.GetProperty("Value").GetString())
            .ShouldBe(["Primary", "Secondary"]);
        type.GetProperty("Sortable").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task GetEmployees_ReturnsPaginatedAndProjected()
    {
        var e1Id = Guid.Empty;
        var e2Id = Guid.Empty;
        var suffix = Guid.NewGuid().ToString("N")[..6];

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Sales" };
            var shift = new Shift { OrganizationId = DefaultOrganizationId, Name = "Day Shift" };
            db.Departments.Add(dept);
            db.Shifts.Add(shift);
            await db.SaveChangesAsync();

            var u1 = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c_{suffix}_1", Email = $"u1_{suffix}@test.com", FirstName = "User1",
                OrganizationId = DefaultOrganizationId
            };
            var u2 = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c_{suffix}_2", Email = $"u2_{suffix}@test.com", FirstName = "User2",
                OrganizationId = DefaultOrganizationId
            };
            await db.Users.AddRangeAsync(u1, u2);

            var e1 = new Employee
            {
                UserId = u1.Id,
                OrganizationId = DefaultOrganizationId,
                EmployeeCode = "SALES-001",
                Status = EmployeeStatus.Separated,
                NumberOfChildren = 3,
                IsSpeciallyAbled = true,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId,
                        DepartmentId = dept.Id, ShiftId = shift.Id
                    }
                ]
            };
            var e2 = new Employee
            {
                UserId = u2.Id,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId,
                        DepartmentId = dept.Id
                    }
                ]
            };
            await db.Employees.AddRangeAsync(e1, e2);
            await db.SaveChangesAsync();

            var contact = new Contact
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = e1.Id, UserId = u1.Id, Phone = "111-222-3333",
                Email = u1.Email
            };
            var image = new ProfileImage
                { EmployeeId = e1.Id, Type = ImageType.Employee, ObjectKey = "public/employees/e1-profile.png" };
            var userImage = new ProfileImage
                { UserId = u2.Id, Type = ImageType.User, ObjectKey = "public/users/e2-profile.png" };
            var bankDetail = new BankDetail
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = e1.Id, BankName = "Test Bank",
                AccountNumber = "123456", BankRoutingCode = "TEST0123456", NationalTaxId = "ABCDE1234F"
            };
            db.Contacts.Add(contact);
            db.ProfileImages.Add(image);
            db.ProfileImages.Add(userImage);
            db.BankDetails.Add(bankDetail);

            var separation = new EmployeeSeparation
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = e1.Id,
                SeparationType = SeparationType.Termination,
                LastWorkingDay = DateOnly.FromDateTime(DateTime.UtcNow),
                Reason = "Performance",
                SettlementDone = false
            };
            db.EmployeeSeparations.Add(separation);

            await db.SaveChangesAsync();
            e1Id = e1.Id;
            e2Id = e2.Id;
        });

        var client = CreateClient();
        var req = new GetEmployeesRequest
        {
            Page = 1,
            PageSize = 10,
            Filter = "DepartmentName=Sales"
        };

        var (rsp, res) =
            await client.GETAsync<GetEmployeesEndpoint, GetEmployeesRequest, Paging<EmployeeResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBeGreaterThanOrEqualTo(2);
        res.Data.All(e => e.DepartmentName == "Sales").ShouldBeTrue();

        var matchedE1 = res.Data.First(e => e.Id == e1Id);
        matchedE1.EmployeeCode.ShouldBe("SALES-001");
        matchedE1.ShiftName.ShouldBe("Day Shift");
        matchedE1.NumberOfChildren.ShouldBe(3);
        matchedE1.IsSpeciallyAbled.ShouldBeTrue();

        matchedE1.Contact.ShouldNotBeNull();
        matchedE1.Contact.Phone.ShouldBe("111-222-3333");
        matchedE1.ProfileImageUrl.ShouldEndWith("public/employees/e1-profile.png");
        matchedE1.ProfileImageConcurrencyToken.ShouldNotBeNullOrWhiteSpace();

        var matchedE2 = res.Data.First(e => e.Id == e2Id);

        // User images are exposed by /me, independently of employee images.
        matchedE2.ProfileImageUrl.ShouldBeNull();
        matchedE2.ProfileImageConcurrencyToken.ShouldBeNull();

        matchedE1.BankDetail.ShouldNotBeNull();
        matchedE1.BankDetail.BankName.ShouldBe("Test Bank");
        matchedE1.BankDetail.NationalTaxId.ShouldBe("ABCDE1234F");

        matchedE1.SeparationDetails.ShouldNotBeNull();
        matchedE1.SeparationDetails.SeparationType.ShouldBe(SeparationType.Termination);
        matchedE1.SeparationDetails.Reason.ShouldBe("Performance");
        matchedE1.SeparationDetails.SettlementDone.ShouldBeFalse();
    }

    [Fact]
    public async Task GetEmployees_WithFilter_ReturnsFilteredResults()
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var uniqueName = $"FilterTarget_{suffix}";

        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c_{suffix}_3", Email = $"u3_{suffix}@test.com", FirstName = uniqueName,
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            var emp = new Employee
            {
                UserId = user.Id,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Inactive,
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
        });

        var client = CreateClient();

        var req = new GetEmployeesRequest
        {
            Filter = $"FirstName={uniqueName},Status=Inactive"
        };

        var (rsp, res) =
            await client.GETAsync<GetEmployeesEndpoint, GetEmployeesRequest, Paging<EmployeeResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);
        res.Data.First().FirstName.ShouldBe(uniqueName);
        res.Data.First().Status.ShouldBe(EmployeeStatus.Inactive);
    }
}