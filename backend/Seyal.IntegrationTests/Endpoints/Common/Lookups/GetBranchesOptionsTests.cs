using System.Net;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common.Lookups;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Common.Lookups;

public class GetBranchesOptionsTests(SeyalAppFixture app) : LookupTestBase(app)
{
    [Theory, InlineData(LookupContext.PublicHolidayTarget, AppPermissions.PublicHolidaysManage, false),
     InlineData(LookupContext.PublicHolidayTarget, AppPermissions.PublicHolidaysManage, true),
     InlineData(LookupContext.ResignationPolicyTarget, AppPermissions.ResignationsManage, false),
     InlineData(LookupContext.ResignationPolicyTarget, AppPermissions.ResignationsManage, true)]
    public async Task HolidayAndResignationTargets_AllowEmptyBranches_WithGlobalOrBranchAuthority(LookupContext context,
        string permission,
        bool global)
    {
        var branch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Empty target", Code = "EMPTY" };
        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(branch);
            await db.SaveChangesAsync();
        });
        var client = global
                         ? CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-Permissions", permission))
                         : ScopedClient(permission, [branch.Id]);
        var (rsp, page) = await client.GETAsync<GetBranchesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                              new() { Context = context, BranchId = branch.Id });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Single().Id.ShouldBe(branch.Id);
    }

    [Theory, InlineData(LookupContext.PublicHolidayTarget, AppPermissions.PublicHolidaysManage),
     InlineData(LookupContext.ResignationPolicyTarget, AppPermissions.ResignationsManage)]
    public async Task HolidayAndResignationTargets_RejectUnrelatedPermission_AndExcludeDepartmentOnlyScope(
        LookupContext context,
        string permission)
    {
        var subject = await SeedAsync("Department authority");
        var client = ScopedClient(permission, [], [subject.Department.Id]);
        var (rsp, page) =
            await client.GETAsync<GetBranchesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                new() { Context = context });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Count.ShouldBe(0);
        var unrelated = ScopedClient(AppPermissions.AttendanceManage, [subject.Branch.Id]);
        var (denied, _) =
            await unrelated.GETAsync<GetBranchesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                new() { Context = context });
        denied.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GlobalRoleAssignmentScope_IncludesBranchesWithoutDepartmentsOrEmployees()
    {
        var branch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Empty role branch", Code = "EMPTY" };
        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(branch);
            await db.SaveChangesAsync();
        });
        var client = CreateClient(c => c.DefaultRequestHeaders.Add(
            "X-Test-Permissions",
            AppPermissions.RoleAssignmentsManage));
        var (rsp, page) = await client.GETAsync<GetBranchesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                              new() { Context = LookupContext.RoleAssignmentTarget, BranchId = branch.Id });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Single().Id.ShouldBe(branch.Id);
    }

    [Theory, InlineData(LookupContext.AttendancePolicyFilter, AppPermissions.AttendanceManage),
     InlineData(LookupContext.AttendancePolicyFilter, AppPermissions.AttendanceRead),
     InlineData(LookupContext.ShiftFilter, AppPermissions.EmployeesManage),
     InlineData(LookupContext.WorkWeekProfileFilter, AppPermissions.AttendanceRead),
     InlineData(LookupContext.PublicHolidayFilter, AppPermissions.PublicHolidaysManage),
     InlineData(LookupContext.LeavePolicyFilter, AppPermissions.LeavesRead),
     InlineData(LookupContext.WfhPolicyFilter, AppPermissions.AttendanceRead),
     InlineData(LookupContext.ResignationPolicyFilter, AppPermissions.ResignationsManage)]
    public async Task PolicyFilters_UseVisiblePolicyRecords_AndDoNotExpandOrganizationDefaults(LookupContext context,
        string permission)
    {
        var allowed = await SeedAsync("Policy branch");
        var unused = await SeedAsync("No policy");
        var hidden = await SeedAsync("Hidden policy");
        await ExecuteDbContextAsync(async db =>
        {
            foreach (var branch in new Guid?[] { allowed.Branch.Id, hidden.Branch.Id, null })
            {
                switch (context)
                {
                    case LookupContext.AttendancePolicyFilter:
                        db.AttendancePolicies.Add(new() { OrganizationId = DefaultOrganizationId, BranchId = branch });

                        break;
                    case LookupContext.ShiftFilter:
                        db.Shifts.Add(
                            new() { OrganizationId = DefaultOrganizationId, BranchId = branch, Name = "Shift" });

                        break;
                    case LookupContext.WorkWeekProfileFilter:
                        db.WorkWeekProfiles.Add(
                            new()
                            {
                                OrganizationId = DefaultOrganizationId, BranchId = branch, Name = $"Week {branch}"
                            });

                        break;
                    case LookupContext.PublicHolidayFilter:
                        db.PublicHolidays.Add(
                            new()
                            {
                                OrganizationId = DefaultOrganizationId, BranchId = branch, Name = $"Holiday {branch}",
                                Date = new(2026, 12, 1)
                            });

                        break;
                    case LookupContext.LeavePolicyFilter:
                        db.LeavePolicies.Add(
                            new()
                            {
                                OrganizationId = DefaultOrganizationId, BranchId = branch, Type = LeavePolicyType.Casual
                            });

                        break;
                    case LookupContext.ResignationPolicyFilter:
                        db.ResignationPolicies.Add(new() { OrganizationId = DefaultOrganizationId, BranchId = branch });

                        break;
                    case LookupContext.WfhPolicyFilter:
                        db.WfhPolicies.Add(new() { OrganizationId = DefaultOrganizationId, BranchId = branch });

                        break;
                }
            }
            await db.SaveChangesAsync();
        });
        var client = ScopedClient(permission, [allowed.Branch.Id, unused.Branch.Id]);
        var (rsp, page) =
            await client.GETAsync<GetBranchesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                new() { Context = context });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Select(o => o.Id).ShouldBe([allowed.Branch.Id]);
        var (_, narrowed) = await client.GETAsync<GetBranchesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                                new() { Context = context, DepartmentId = allowed.Department.Id });
        narrowed.Count.ShouldBe(0);
    }

    [Theory, InlineData(LookupContext.WfhPolicyFilter, AppPermissions.AttendanceManage),
     InlineData(LookupContext.LeavePolicyFilter, AppPermissions.LeavesManage),
     InlineData(LookupContext.CandidateFilter, AppPermissions.EmployeesRead)]
    public async Task FilterContexts_DoNotSubstituteRelatedManagementOrReadPermissions(LookupContext context,
        string permission)
    {
        var client = ScopedClient(permission, [DefaultBranchId]);
        var (rsp, _) = await client.GETAsync<GetBranchesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                           new() { Context = context });
        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory, InlineData(LookupContext.DepartmentFilter, AppPermissions.DepartmentsManage),
     InlineData(LookupContext.DepartmentFilter, AppPermissions.EmployeesRead),
     InlineData(LookupContext.DesignationFilter, AppPermissions.DesignationsManage),
     InlineData(LookupContext.DesignationFilter, AppPermissions.EmployeesRead)]
    public async Task OrganizationFilters_UseVisibleRecords_WithEitherReadPermission(LookupContext context,
        string permission)
    {
        var allowed = await SeedAsync("Allowed organization");
        var empty = await SeedAsync("No designation");
        await SeedAsync("Out of scope");
        await ExecuteDbContextAsync(async db =>
        {
            db.Designations.Add(
                new() { OrganizationId = DefaultOrganizationId, DepartmentId = allowed.Department.Id, Title = "Lead" });
            await db.SaveChangesAsync();
        });
        var client = ScopedClient(permission, [allowed.Branch.Id, empty.Branch.Id]);
        var (rsp, page) =
            await client.GETAsync<GetBranchesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                new() { Context = context });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Select(o => o.Id).Order().ShouldBe(
            (context == LookupContext.DepartmentFilter
                 ? new[] { allowed.Branch.Id, empty.Branch.Id }
                 : new[] { allowed.Branch.Id }).Order());
    }

    [Theory, InlineData(LookupContext.DepartmentTarget, AppPermissions.DepartmentsManage),
     InlineData(LookupContext.ApprovalConfigurationTarget, AppPermissions.ApprovalsManage)]
    public async Task BranchTargets_RequireBranchWideMutationScope(LookupContext context, string permission)
    {
        var allowed = await SeedAsync("Writable branch");
        var hidden = await SeedAsync("Department only");
        var client = ScopedClient(permission, [allowed.Branch.Id], [hidden.Department.Id]);
        var (rsp, page) =
            await client.GETAsync<GetBranchesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                new() { Context = context });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Select(o => o.Id).ShouldBe([allowed.Branch.Id]);
    }

    [Fact]
    public async Task DesignationTarget_ExposesParentOfWritableDepartment_WithoutExistingDesignations()
    {
        var allowed = await SeedAsync("Writable department");
        await SeedAsync("Hidden department");
        var client = ScopedClient(AppPermissions.DesignationsManage, [], [allowed.Department.Id]);
        var (rsp, page) = await client.GETAsync<GetBranchesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                              new() { Context = LookupContext.DesignationTarget });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Select(o => o.Id).ShouldBe([allowed.Branch.Id]);
        var (_, filters) = await client.GETAsync<GetBranchesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                               new() { Context = LookupContext.DesignationFilter });
        filters.Count.ShouldBe(0);
    }

    [Fact]
    public async Task BranchWidePolicyTargets_ExcludeDepartmentOnlyAuthority()
    {
        var subject = await SeedAsync("Department grant");
        var client = ScopedClient(AppPermissions.AttendanceManage, [], [subject.Department.Id]);
        var (rsp, page) = await client.GETAsync<GetBranchesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                              new() { Context = LookupContext.AttendancePolicyTarget });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Count.ShouldBe(0);
    }

    [Fact]
    public async Task DepartmentGrant_ExposesParentBranch_WithoutDirectoryPermission()
    {
        var allowed = await SeedAsync("Department parent");
        await SeedAsync("Hidden");
        var client = ScopedClient(AppPermissions.EmployeesManage, [], [allowed.Department.Id]);
        var (rsp, page) = await client.GETAsync<GetBranchesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                              new() { Context = LookupContext.OnboardingTarget });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Select(o => o.Id).ShouldBe([allowed.Branch.Id]);
    }

    [Fact]
    public async Task Filters_UseHistoricalOwnership_AfterEmployeeTransfer()
    {
        var original = await SeedAsync("Historical");
        var next = await SeedAsync("Destination");
        await ExecuteDbContextAsync(async db =>
        {
            db.TimeSheets.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = original.Employee.Id, Date = new(2020, 1, 1)
                });
            await db.SaveChangesAsync();
            var assignment = await db.EmployeeAssignments.SingleAsync(a => a.EmployeeId == original.Employee.Id);
            assignment.EffectiveTo = new(2021, 1, 1);
            db.EmployeeAssignments.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = original.Employee.Id,
                    BranchId = next.Branch.Id, DepartmentId = next.Department.Id, EffectiveFrom = new(2021, 1, 1)
                });
            await db.SaveChangesAsync();
        });
        var client = ScopedClient(AppPermissions.AttendanceRead, [original.Branch.Id]);
        var (rsp, page) = await client.GETAsync<GetBranchesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                              new() { Context = LookupContext.TimesheetFilter });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Select(o => o.Id).ShouldBe([original.Branch.Id]);
    }
}