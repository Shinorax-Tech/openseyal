using Gridify;
using Microsoft.AspNetCore.Http;
using Seyal.Features.Approvals;
using Seyal.Features.LeaveManagement;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services.Approvals;

public class ApprovalResponseQueriesTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task ListEnrichmentRequiresCapabilitiesInThePagedSqlProjection()
    {
        var page = new Paging<EmployeeLeaveRequestResponse>
        {
            Data =
            [
                new()
                {
                    Id = Guid.NewGuid()
                }
            ],
            Count = 1
        };
        await Should.ThrowAsync<InvalidOperationException>(()
            => ApprovalResponseQueries.EnrichAsync(new DefaultHttpContext(), page));
    }
}