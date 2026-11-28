using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;
using Seyal.Features.Attendance.Wfh;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Wfh;

public class RejectWfhRequestEndpointTests(SeyalAppFixture app) : WfhTestBase(app)
{
    [Theory, InlineData(false), InlineData(true)]
    public async Task RejectionReleasesPendingDays(bool customYear)
    {
        Guid requestId;

        if (customYear)
        {
            await SeedPolicyAsync(period: WfhAllocationPeriod.Yearly, resetMonth: 4);
            var (created, request) = await CreateIdempotentClient()
                                         .POSTAsync<CreateMyWfhRequestEndpoint, CreateWfhRequest, WfhRequestResponse>(
                                             new()
                                             {
                                                 StartDate = new(2027, 3, 31), EndDate = new(2027, 4, 1),
                                                 Reason = "Boundary"
                                             });
            created.StatusCode.ShouldBe(HttpStatusCode.Created);
            requestId = request.Id;
        }
        else
            requestId = (await SeedRequestAsync()).Id;
        var client = await CreateApproverClientAsync();
        var token = await GetApprovalStepTokenAsync(requestId);
        var (response, body) = await client
                                   .ReviewAsync<WfhRequestResponse>(
                                       this,
                                       ApprovalRequestType.Wfh,
                                       ApprovalDecision.Reject,
                                       false,
                                       new()
                                           { Id = requestId, IfMatch = $"\"{token}\"", Reason = "Coverage" });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.Status.ShouldBe(RequestStatus.Rejected);
        body.RejectedReason.ShouldBe("Coverage");
        var balances = await ExecuteDbContextAsync(db => db.WfhBalances.AsNoTracking()
                                                           .Where(b => b.EmployeeId == DefaultEmployeeId)
                                                           .ToListAsync());
        balances.Count.ShouldBe(customYear ? 2 : 1);
        balances.All(b => b.PendingDays == 0 && b.UsedDays == 0).ShouldBeTrue();
    }
}