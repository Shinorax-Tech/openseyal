using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Features.LeaveManagement;
using Seyal.Features.LeaveManagement.Requests;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Requests;

public class GetRequestsDepartmentScopeTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task DepartmentScope_ListsOnlyRequestsInTheGrantedDepartment()
    {
        var seed = await SeedDepartmentScopeRequestsAsync();
        var client = CreateDepartmentManagerClient(seed);

        var (http, page) = await client
                               .GETAsync<GetRequestsEndpoint, GetRequestsRequest, Paging<EmployeeLeaveRequestResponse>>(
                                   new() { ActionableOnly = true });

        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        page.Count.ShouldBe(1);
        page.Data.Single().Id.ShouldBe(seed.OwnRequestId);
        page.Data.Single().CanApprove.ShouldBeFalse();
        page.Data.Single().CanOverride.ShouldBeTrue();
    }
}