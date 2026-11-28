using System.Net;
using FastEndpoints;
using Seyal.Features.LeaveManagement;
using Seyal.Features.LeaveManagement.Requests;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Requests;

public class GetRequestDepartmentScopeTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task DepartmentManager_CannotReadRequestOutsideGrantedDepartment()
    {
        var seed = await SeedDepartmentScopeRequestsAsync();
        var client = CreateDepartmentManagerClient(seed);

        var (http, _) = await client
                            .GETAsync<GetRequestEndpoint, GetRequestRequest, EmployeeLeaveRequestResponse>(
                                new() { Id = seed.OtherRequestId });

        http.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}