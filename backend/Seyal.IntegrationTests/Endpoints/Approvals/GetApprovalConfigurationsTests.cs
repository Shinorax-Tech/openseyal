using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities.Approvals;
using Seyal.Features.Approvals;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Approvals;

public class GetApprovalConfigurationsTests(SeyalAppFixture app) : ApprovalConfigurationTestBase(app)
{
    [Theory, InlineData(false), InlineData(true)]
    public async Task ListCapabilities_ResolveEmployeeAndDepartmentScope_AndDenyReadableOrganizationDefaults(
        bool reports)
    {
        var subject = await SeedSubjectAsync(reports);
        var organization = new ApprovalConfiguration { OrganizationId = DefaultOrganizationId };
        var branch = new ApprovalConfiguration { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId };
        var department = new ApprovalConfiguration
            { OrganizationId = DefaultOrganizationId, DepartmentId = subject.Department.Id };
        var employee = new ApprovalConfiguration
            { OrganizationId = DefaultOrganizationId, EmployeeId = subject.Employee.Id };
        await ExecuteDbContextAsync(async db =>
        {
            await db.ApprovalConfigurations.AddRangeAsync(organization, branch, department, employee);
            await db.SaveChangesAsync();
        });
        var client = reports ? ScopedClient([], reports: true) : ScopedClient([], [subject.Department.Id]);
        var (rsp, page) =
            await client
                .GETAsync<GetApprovalConfigurationsEndpoint, GetApprovalConfigurationsRequest,
                    Paging<ApprovalConfigurationResponse>>(new());
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Select(r => r.Id).ShouldNotContain(branch.Id);
        (await rsp.Content.ReadAsStringAsync()).ShouldContain(
            "\"organization_default_requires_global_approvals_manage\"");
        var organizationResponse = page.Data.Single(r => r.Id == organization.Id);
        organizationResponse.CanEdit.ShouldBeFalse();
        organizationResponse.CanDelete.ShouldBeFalse();
        organizationResponse.EditDenialReason.ShouldBe(
            ApprovalConfigurationDenialCode.OrganizationDefaultRequiresGlobalApprovalsManage);
        organizationResponse.DeleteDenialReason.ShouldBe(organizationResponse.EditDenialReason);
        var employeeResponse = page.Data.Single(r => r.Id == employee.Id);
        employeeResponse.CanEdit.ShouldBeTrue();
        employeeResponse.CanDelete.ShouldBeTrue();
        employeeResponse.EditDenialReason.ShouldBeNull();
        employeeResponse.DeleteDenialReason.ShouldBeNull();
        if (!reports)
            page.Data.Single(r => r.Id == department.Id).CanEdit.ShouldBeTrue();
    }
}