using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Features.Approvals;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Requests;

public class ApproveRequestDepartmentScopeTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task DepartmentManager_CannotApproveRequestByDepartmentScopeAlone()
    {
        var seed = await SeedDepartmentScopeRequestsAsync();
        var client = CreateDepartmentManagerClient(seed);
        var token = await GetConcurrencyTokenAsync<LeaveRequest>(seed.OwnRequestId);

        var (http, _) = await client
                            .ReviewAsync<EmptyResponse>(
                                this,
                                ApprovalRequestType.Leave,
                                ApprovalDecision.Approve,
                                false,
                                new()
                                {
                                    Id = seed.OwnRequestId,
                                    IfMatch = $"\"{token}\""
                                });

        http.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}