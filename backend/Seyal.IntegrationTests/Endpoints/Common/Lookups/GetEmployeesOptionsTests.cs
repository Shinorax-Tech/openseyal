using System.Net;
using System.Text.Json;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Features.Common.Lookups;
using Seyal.Features.Files.Attachments;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Common.Lookups;

public class GetEmployeesOptionsTests(SeyalAppFixture app) : LookupTestBase(app)
{
    [Fact]
    public async Task AuditActors_ComeFromVisibleRecords_WithoutDirectoryAccess_OrInferringUserOnlyActors()
    {
        var actor = await SeedAsync("Visible audit actor");
        var hidden = await SeedAsync("Hidden actor");
        await ExecuteDbContextAsync(async db =>
        {
            db.AuditLogs.AddRange(
                new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = actor.Branch.Id, EmployeeId = actor.Employee.Id
                },
                new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = actor.Branch.Id, EmployeeId = actor.Employee.Id
                },
                new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = actor.Branch.Id, UserId = hidden.Employee.UserId
                },
                new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = hidden.Branch.Id, EmployeeId = hidden.Employee.Id
                });
            var assignment = await db.EmployeeAssignments.SingleAsync(a => a.EmployeeId == actor.Employee.Id);
            assignment.BranchId = hidden.Branch.Id;
            assignment.DepartmentId = hidden.Department.Id;
            await db.SaveChangesAsync();
        });
        var client = ScopedClient(AppPermissions.AuditLogsRead, [actor.Branch.Id]);
        var (rsp, page) = await client.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                              new()
                              {
                                  Context = LookupContext.AuditLogFilter, BranchId = actor.Branch.Id, PageSize = 1
                              });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Count.ShouldBe(1);
        page.Data.Single().Id.ShouldBe(actor.Employee.Id);
        var unrelated = ScopedClient(AppPermissions.EmployeesRead, [actor.Branch.Id]);
        var (denied, _) = await unrelated.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                              new() { Context = LookupContext.AuditLogFilter });
        denied.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task FileFilter_PreservesStoredBranch_AndMirrorsFileListDepartment_AfterTransfer()
    {
        var subject = await SeedAsync("Historical file owner");
        var next = await SeedAsync("Current organization");
        await ExecuteDbContextAsync(async db =>
        {
            db.Files.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = subject.Employee.Id,
                    UploadedById = subject.Employee.Id, BranchId = subject.Branch.Id, BranchName = subject.Branch.Name,
                    Name = "Visible leave proof", Purpose = FilePurpose.LeaveProof
                });
            db.Files.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = next.Employee.Id,
                    UploadedById = next.Employee.Id, BranchId = next.Branch.Id, Name = "Hidden proof",
                    Purpose = FilePurpose.LeaveProof
                });
            await db.SaveChangesAsync();
            var assignment = await db.EmployeeAssignments.SingleAsync(a => a.EmployeeId == subject.Employee.Id);
            assignment.BranchId = next.Branch.Id;
            assignment.DepartmentId = next.Department.Id;
            await db.SaveChangesAsync();
        });
        var client = ScopedClient(AppPermissions.LeavesRead, [subject.Branch.Id]);
        var request = new LookupRequest { Context = LookupContext.FileFilter, BranchId = subject.Branch.Id };
        var (rsp, page) =
            await client.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(request);
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Single().Id.ShouldBe(subject.Employee.Id);
        var (_, branches) =
            await client.GETAsync<GetBranchesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(request);
        branches.Data.Single().Id.ShouldBe(subject.Branch.Id);
        var (_, departments) =
            await client.GETAsync<GetDepartmentsOptionsEndpoint, LookupRequest, Paging<LookupOption>>(request);
        departments.Data.Single().Id.ShouldBe(next.Department.Id);
        var (_, files) = await client.GETAsync<GetFilesEndpoint,
                             GetFilesRequest, Paging<FileResponse>>(new());
        files.Count.ShouldBe(1);
        files.Data.Single().BranchId.ShouldBe(branches.Data.Single().Id);
        files.Data.Single().DepartmentId.ShouldBe(departments.Data.Single().Id);
    }

    [Fact]
    public async Task RoleAssignmentTargets_UseDelegationScope_ExcludeSelf_AndAdmitGlobalRoleManagers()
    {
        var subject = await SeedAsync(
                          "Role target",
                          existingBranch: await ExecuteDbContextAsync(db
                                              => db.Branches.SingleAsync(b => b.Id == DefaultBranchId)));
        await SeedAsync("Hidden target");
        var delegateClient = ScopedClient(AppPermissions.RoleAssignmentsManage, [DefaultBranchId]);
        var (rsp, delegated) =
            await delegateClient.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                new() { Context = LookupContext.RoleAssignmentTarget });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        delegated.Data.Select(o => o.Id).ShouldBe([subject.Employee.Id]);
        var globalClient =
            CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.RolesManage));
        var (_, global) = await globalClient.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                              new() { Context = LookupContext.RoleAssignmentTarget, BranchId = DefaultBranchId });
        global.Data.Select(o => o.Id).ShouldContain(DefaultEmployeeId);
        var scopedRoleManager = ScopedClient(AppPermissions.RolesManage, [DefaultBranchId]);
        var (denied, _) =
            await scopedRoleManager.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                new() { Context = LookupContext.RoleAssignmentTarget });
        denied.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task
        TeamMonitorFilter_UsesDatedAssignmentsWithoutTimesheets_IncludesReportsAndExcludesExitedEmployees()
    {
        var report = await SeedAsync("Live report", true);
        var exited = await SeedAsync("Former report", true);
        var future = await SeedAsync("Future report", true);
        await SeedAsync("Unrelated");
        var date = DateOnly.FromDateTime(DateTime.UtcNow);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Employees.FindAsync(exited.Employee.Id))!.ExitDate = date.AddDays(-1);
            var employee = await db.Employees.Include(e => e.Assignments).SingleAsync(e => e.Id == future.Employee.Id);
            employee.JoinedAt = date.AddDays(1);
            employee.Assignments.Single().EffectiveFrom = employee.JoinedAt;
            await db.SaveChangesAsync();
        });
        var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"));
        var (rsp, page) = await client.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                              new() { Context = LookupContext.TeamMonitorFilter, Date = date });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Select(o => o.Id).Order().ShouldBe(new[] { DefaultEmployeeId, report.Employee.Id }.Order());
        var (_, later) = await client.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                             new()
                             {
                                 Context = LookupContext.TeamMonitorFilter, Date = date.AddDays(1),
                                 BranchId = future.Branch.Id
                             });
        later.Data.Single().Id.ShouldBe(future.Employee.Id);
    }

    [Fact]
    public async Task ApprovalRuleEmployeeChoices_FollowDirectReportScope_AndVisibleConfigurations()
    {
        var report = await SeedAsync("Direct report", true);
        var noRule = await SeedAsync("Report without rule", true);
        var unrelated = await SeedAsync("Unrelated");
        await ExecuteDbContextAsync(async db =>
        {
            db.ApprovalConfigurations.AddRange(
                new() { OrganizationId = DefaultOrganizationId, EmployeeId = report.Employee.Id },
                new() { OrganizationId = DefaultOrganizationId, EmployeeId = unrelated.Employee.Id },
                new() { OrganizationId = DefaultOrganizationId });
            await db.SaveChangesAsync();
        });
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.ApprovalsManage);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[]
                        { new PermissionScopeClaim(AppPermissions.ApprovalsManage, false, [], [], true) }));
        });
        var (rsp, filters) = await client.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                                 new() { Context = LookupContext.ApprovalConfigurationFilter });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        filters.Data.Select(o => o.Id).ShouldBe([report.Employee.Id]);
        var (_, targets) = await client.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                               new() { Context = LookupContext.ApprovalConfigurationTarget });
        targets.Data.Select(o => o.Id).Order().ShouldBe(new[] { report.Employee.Id, noRule.Employee.Id }.Order());
        var (_, empty) = await client.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                             new()
                             {
                                 Context = LookupContext.ApprovalConfigurationTarget, BranchId = unrelated.Branch.Id
                             });
        empty.Count.ShouldBe(0);
    }

    [Fact]
    public async Task DatedTargets_UseTheEffectiveAssignment_InsteadOfTodaysBranch()
    {
        var original = await SeedAsync("Transferring");
        var destination = await SeedAsync("Future branch");
        var effective = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(1);
        await ExecuteDbContextAsync(async db =>
        {
            var assignment = await db.EmployeeAssignments.SingleAsync(a => a.EmployeeId == original.Employee.Id);
            assignment.EffectiveTo = effective;
            db.EmployeeAssignments.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = original.Employee.Id,
                    BranchId = destination.Branch.Id, DepartmentId = destination.Department.Id,
                    EffectiveFrom = effective
                });
            await db.SaveChangesAsync();
        });
        var client = ScopedClient(AppPermissions.PayrollManage, [destination.Branch.Id]);
        var (_, before) = await client.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                              new()
                              {
                                  Context = LookupContext.SalaryRevisionTarget, Date = effective.AddDays(-1),
                                  Search = "Transferring"
                              });
        var (rsp, after) = await client.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                               new()
                               {
                                   Context = LookupContext.SalaryRevisionTarget, Date = effective,
                                   Search = "Transferring"
                               });
        before.Count.ShouldBe(0);
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        after.Data.Select(o => o.Id).ShouldBe([original.Employee.Id]);
    }

    [Fact]
    public async Task AssignedReviewerFilter_WorksWithoutDirectoryOrModulePermission()
    {
        var subject = await SeedAsync("Assigned subject");
        await SeedAsync("Unrelated");
        await ExecuteDbContextAsync(async db =>
        {
            var request = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = subject.Employee.Id,
                StartDate = new(2026, 1, 1), EndDate = new(2026, 1, 1), TotalDays = 1
            };
            db.LeaveRequests.Add(request);
            await db.SaveChangesAsync();
            db.ApprovalRounds.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = subject.Employee.Id,
                    BranchId = request.BranchId,
                    BranchName = request.BranchName, DepartmentId = request.DepartmentId,
                    DepartmentName = request.DepartmentName,
                    TargetRequestId = request.Id, LeaveRequestId = request.Id,
                    RequestType = ApprovalRequestType.Leave, Number = 1, ConfigurationSnapshot = "{}",
                    Steps =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EmployeeId = subject.Employee.Id,
                            BranchId = request.BranchId, BranchName = request.BranchName,
                            DepartmentId = request.DepartmentId, DepartmentName = request.DepartmentName,
                            ApproverEmployeeId = DefaultEmployeeId, ApproverName = "Reviewer"
                        }
                    ]
                });
            await db.SaveChangesAsync();
        });
        var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"));
        var (rsp, page) = await client.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                              new() { Context = LookupContext.LeaveRequestFilter });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Select(o => o.Id).ShouldBe([subject.Employee.Id]);
    }

    [Fact]
    public async Task SoftDeletedEmployees_AreExcludedFromMutationTargets()
    {
        var subject = await SeedAsync("Archived");
        await ExecuteDbContextAsync(async db =>
        {
            var employee = await db.Employees.FindAsync(subject.Employee.Id);
            employee!.DeletedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        });
        var client = CreateClient();
        var (_, page) = await client.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                            new() { Context = LookupContext.EmployeeTarget, BranchId = subject.Branch.Id });
        page.Count.ShouldBe(0);
    }

    [Fact]
    public async Task OperationContexts_TranslateToScopedSql_ForEveryPicker()
    {
        var client = CreateClient();

        foreach (var context in Enum.GetValues<LookupContext>())
        {
            var request = new LookupRequest { Context = context, Date = DateOnly.FromDateTime(DateTime.UtcNow) };
            var (employees, _) =
                await client.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(request);
            var branchOnly = context is LookupContext.AttendancePolicyTarget or
                                        LookupContext.LeavePolicyTarget or
                                        LookupContext.WfhPolicyTarget or
                                        LookupContext.PayrollRunTarget or
                                        LookupContext.PublicHolidayTarget or
                                        LookupContext.ResignationPolicyTarget;
            employees.StatusCode.ShouldBe(
                branchOnly ? HttpStatusCode.BadRequest : HttpStatusCode.OK,
                context.ToString());
            var (branches, _) =
                await client.GETAsync<GetBranchesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(request);
            branches.StatusCode.ShouldBe(HttpStatusCode.OK, context.ToString());
            var (departments, _) =
                await client.GETAsync<GetDepartmentsOptionsEndpoint, LookupRequest, Paging<LookupOption>>(request);
            departments.StatusCode.ShouldBe(
                branchOnly ? HttpStatusCode.BadRequest : HttpStatusCode.OK,
                context.ToString());
        }
    }

    [Fact]
    public async Task MutationTargets_UseConsumingPermissionAndDepartmentScope()
    {
        var allowed = await SeedAsync("Allowed");
        await SeedAsync("Hidden", existingBranch: allowed.Branch);
        var client = ScopedClient(AppPermissions.PayrollManage, [], [allowed.Department.Id]);
        var (rsp, page) = await client.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                              new()
                              {
                                  Context = LookupContext.PayrollAdjustmentTarget, BranchId = allowed.Branch.Id,
                                  DepartmentId = allowed.Department.Id, Date = DateOnly.FromDateTime(DateTime.UtcNow)
                              });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Count.ShouldBe(1);
        page.Data.Single().Id.ShouldBe(allowed.Employee.Id);
        var (denied, _) = await client.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                              new() { Context = LookupContext.EmployeeTarget });
        denied.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task SupervisorFilter_OnlyExposesVisibleRecords_WithoutDirectoryPermission()
    {
        var allowed = await SeedAsync("Report", true);
        var hidden = await SeedAsync("Hidden");
        await ExecuteDbContextAsync(async db =>
        {
            db.TimeSheets.AddRange(
                new TimeSheet
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = allowed.Employee.Id, Date = new(2026, 1, 1)
                },
                new TimeSheet
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = hidden.Employee.Id, Date = new(2026, 1, 1)
                });
            await db.SaveChangesAsync();
        });
        var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"));
        var (rsp, page) = await client.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                              new() { Context = LookupContext.TimesheetFilter });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Select(o => o.Id).ShouldBe([allowed.Employee.Id]);
        var (_, empty) = await client.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                             new() { Context = LookupContext.TimesheetFilter, BranchId = hidden.Branch.Id });
        empty.Count.ShouldBe(0);
    }

    [Fact]
    public async Task SearchAndPagination_AreAppliedBeforeCount_AndInvalidContextsFail()
    {
        var prefix = "Picker" + Guid.NewGuid().ToString("N");
        await SeedAsync(prefix + " A");
        await SeedAsync(prefix + " B");
        var client = CreateClient();
        var (_, first) = await client.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                             new() { Context = LookupContext.EmployeeTarget, Search = prefix.ToLower(), PageSize = 1 });
        var (_, second) = await client.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                              new()
                              {
                                  Context = LookupContext.EmployeeTarget, Search = prefix, PageSize = 1, Page = 2
                              });
        first.Count.ShouldBe(2);
        second.Count.ShouldBe(2);
        first.Data.Single().Id.ShouldNotBe(second.Data.Single().Id);
        var (invalid, _) = await client.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                               new() { Context = (LookupContext)999 });
        invalid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}