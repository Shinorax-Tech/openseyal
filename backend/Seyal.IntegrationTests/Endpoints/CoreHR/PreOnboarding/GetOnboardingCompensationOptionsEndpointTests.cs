using System.Net;
using FastEndpoints;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.PreOnboarding;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.PreOnboarding;

public class GetOnboardingCompensationOptionsEndpointTests(SeyalAppFixture app) : PreOnboardingTestBase(app)
{
    [Fact]
    public async Task HrWithoutPayrollPermission_CanSearchActiveComponents()
    {
        var input = await CandidateInputAsync();
        await ExecuteDbContextAsync(async db =>
        {
            db.DeductionComponents.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, DeductionName = "Inactive deduction",
                    Status = ComponentStatus.Inactive
                });
            await db.SaveChangesAsync();
        });
        using var client = CreateClient(c => c.DefaultRequestHeaders.Add(
            "X-Test-Permissions",
            AppPermissions.EmployeesManage));
        var (http, result) =
            await client
                .GETAsync<GetOnboardingCompensationOptionsEndpoint, GetOnboardingCompensationOptionsRequest,
                    OnboardingCompensationOptionsResponse>(
                    new()
                    {
                        BranchId = DefaultBranchId, DepartmentId = input.InitialAssignment.DepartmentId,
                        ComponentType = PayslipLineItemType.Earning, Filter = "Name=*Basic", Page = 1, PageSize = 1
                    });
        http.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.PayrollAvailable.ShouldBeTrue();
        result.Components.Count.ShouldBe(1);
        result.Components.Data.Single().Id.ShouldBe(input.SalaryComponents.Single().ComponentId);
    }

    [Fact]
    public async Task ForeignBranch_IsNotExposed()
    {
        var (http, _) = await CreateClient()
                            .GETAsync<GetOnboardingCompensationOptionsEndpoint, GetOnboardingCompensationOptionsRequest,
                                object>(new() { BranchId = Guid.NewGuid() });
        http.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}