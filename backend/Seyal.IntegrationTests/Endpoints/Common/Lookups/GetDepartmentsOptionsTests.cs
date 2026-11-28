using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Constants;
using Seyal.Features.Common.Lookups;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Common.Lookups;

public class GetDepartmentsOptionsTests(SeyalAppFixture app) : LookupTestBase(app)
{
    [Theory, InlineData(LookupContext.InvitationFilter, AppPermissions.EmployeesRead),
     InlineData(LookupContext.InvitationFilter, AppPermissions.EmployeesManage),
     InlineData(LookupContext.CandidateFilter, AppPermissions.EmployeesManage)]
    public async Task OnboardingFilters_UseRecordScope_InsteadOfEmployeeDirectory(LookupContext context,
        string permission)
    {
        var allowed = await SeedAsync("Onboarding scope");
        var unused = await SeedAsync("No onboarding", existingBranch: allowed.Branch);
        var hidden = await SeedAsync("Hidden onboarding");
        await ExecuteDbContextAsync(async db =>
        {
            foreach (var item in new[] { allowed, hidden })
            {
                if (context == LookupContext.InvitationFilter)
                {
                    db.Invitations.Add(
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, BranchId = item.Branch.Id,
                            DepartmentId = item.Department.Id, InvitedById = DefaultUserId,
                            Token = Guid.NewGuid().ToString(),
                            Email = $"{Guid.NewGuid():N}@test.com", ExpiresAt = DateTime.UtcNow.AddDays(1)
                        });
                }
                else
                {
                    db.CandidateOnboardings.Add(
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, BranchId = item.Branch.Id,
                            DepartmentId = item.Department.Id, CreatedById = DefaultEmployeeId,
                            CreatedByUserId = DefaultUserId,
                            Email = $"{Guid.NewGuid():N}@test.com", ProposedJoiningDate = new(2027, 1, 1)
                        });
                }
            }
            await db.SaveChangesAsync();
        });
        var client = ScopedClient(permission, [], [allowed.Department.Id]);
        var (rsp, page) = await client.GETAsync<GetDepartmentsOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                              new() { Context = context, BranchId = allowed.Branch.Id });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Select(o => o.Id).ShouldBe([allowed.Department.Id]);
    }

    [Theory, InlineData(LookupContext.DepartmentTarget, AppPermissions.DepartmentsManage),
     InlineData(LookupContext.DesignationTarget, AppPermissions.DesignationsManage),
     InlineData(LookupContext.ApprovalConfigurationTarget, AppPermissions.ApprovalsManage)]
    public async Task OrganizationTargets_UseMutationDepartmentScope_AndDependentFilters(LookupContext context,
        string permission)
    {
        var allowed = await SeedAsync("Allowed department");
        var sibling = await SeedAsync("Sibling", existingBranch: allowed.Branch);
        var other = await SeedAsync("Other branch");
        var client = ScopedClient(permission, [], [allowed.Department.Id]);
        var (rsp, page) = await client.GETAsync<GetDepartmentsOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                              new() { Context = context, BranchId = allowed.Branch.Id });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Select(o => o.Id).ShouldBe([allowed.Department.Id]);
        var (_, mismatch) = await client.GETAsync<GetDepartmentsOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                                new()
                                {
                                    Context = context, BranchId = other.Branch.Id, DepartmentId = allowed.Department.Id
                                });
        mismatch.Count.ShouldBe(0);
        var (_, hidden) = await client.GETAsync<GetDepartmentsOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                              new() { Context = context, DepartmentId = sibling.Department.Id });
        hidden.Count.ShouldBe(0);
    }

    [Fact]
    public async Task ApprovalFilters_UseSpecializedVisibility_AndResolveEmployeeAndDepartmentOwners()
    {
        var allowed = await SeedAsync("Visible rules");
        var hidden = await SeedAsync("Hidden rules");
        var unused = await SeedAsync("No rules", existingBranch: allowed.Branch);
        await ExecuteDbContextAsync(async db =>
        {
            db.ApprovalConfigurations.AddRange(
                new() { OrganizationId = DefaultOrganizationId, DepartmentId = allowed.Department.Id },
                new() { OrganizationId = DefaultOrganizationId, EmployeeId = hidden.Employee.Id },
                new() { OrganizationId = DefaultOrganizationId });
            await db.SaveChangesAsync();
        });
        var client = ScopedClient(AppPermissions.ApprovalsManage, [allowed.Branch.Id]);
        var (rsp, page) = await client.GETAsync<GetDepartmentsOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                              new() { Context = LookupContext.ApprovalConfigurationFilter });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Select(o => o.Id).ShouldBe([allowed.Department.Id]);
        var (_, targets) = await client.GETAsync<GetDepartmentsOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                               new()
                               {
                                   Context = LookupContext.ApprovalConfigurationTarget,
                                   DepartmentId = unused.Department.Id
                               });
        targets.Data.Single().Id.ShouldBe(unused.Department.Id);
    }

    [Theory, InlineData(LookupContext.DepartmentTarget), InlineData(LookupContext.DesignationTarget),
     InlineData(LookupContext.ApprovalConfigurationTarget)]
    public async Task ReadPermission_DoesNotGrantMutationTargets(LookupContext context)
    {
        var client = ScopedClient(AppPermissions.EmployeesRead, [DefaultBranchId]);
        var (rsp, _) = await client.GETAsync<GetDepartmentsOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                           new() { Context = context });
        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task DepartmentGrant_AndDependentBranchFilter_DoNotExposeOtherDepartments()
    {
        var allowed = await SeedAsync("Allowed");
        var hidden = await SeedAsync("Hidden");
        var client = ScopedClient(AppPermissions.AttendanceManage, [], [allowed.Department.Id]);
        var (rsp, page) = await client.GETAsync<GetDepartmentsOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                              new()
                              {
                                  Context = LookupContext.SessionTarget, Date = DateOnly.FromDateTime(DateTime.UtcNow),
                                  BranchId = allowed.Branch.Id
                              });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Select(o => o.Id).ShouldBe([allowed.Department.Id]);
        var (_, empty) = await client.GETAsync<GetDepartmentsOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                             new()
                             {
                                 Context = LookupContext.SessionTarget, Date = DateOnly.FromDateTime(DateTime.UtcNow),
                                 BranchId = hidden.Branch.Id, DepartmentId = allowed.Department.Id
                             });
        empty.Count.ShouldBe(0);
    }
}