using System.Net;
using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;
using Seyal.Features.Attendance.Wfh;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Wfh;

public class ApproveWfhRequestEndpointTests(SeyalAppFixture app) : WfhTestBase(app)
{
    [Theory, InlineData(false), InlineData(true)]
    public async Task ApprovalTransfersPendingToUsed(bool customYear)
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
                                       ApprovalDecision.Approve,
                                       false,
                                       new()
                                           { Id = requestId, IfMatch = $"\"{token}\"" });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.Status.ShouldBe(RequestStatus.Approved);
        var balances = await ExecuteDbContextAsync(db => db.WfhBalances.AsNoTracking()
                                                           .Where(b => b.EmployeeId == DefaultEmployeeId)
                                                           .ToListAsync());
        balances.Count.ShouldBe(customYear ? 2 : 1);
        balances.All(b => b.PendingDays == 0 && b.UsedDays == 1).ShouldBeTrue();
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Approval_OwnRequest_RequiresGlobalAuthority(bool global)
    {
        var request = await SeedRequestAsync();
        var token = await TokenAsync(request.Id);
        var client = CreateIdempotentClient(token);
        client.DefaultRequestHeaders.Add(
            "X-Test-PermissionScopes",
            JsonSerializer.Serialize(
                new[]
                {
                    new PermissionScopeClaim(AppPermissions.AttendanceManage, global, [DefaultBranchId])
                }));
        var (response, _) = await client
                                .ReviewAsync<EmptyResponse>(
                                    this,
                                    ApprovalRequestType.Wfh,
                                    ApprovalDecision.Approve,
                                    false,
                                    new() { Id = request.Id, IfMatch = $"\"{token}\"" });
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var balance = await ExecuteDbContextAsync(db => db.WfhBalances.AsNoTracking()
                                                          .SingleAsync(b => b.EmployeeId == DefaultEmployeeId));
        balance.PendingDays.ShouldBe(1);
        balance.UsedDays.ShouldBe(0);
        var stored =
            await ExecuteDbContextAsync(db => db.WfhRequests.AsNoTracking().SingleAsync(r => r.Id == request.Id));
        stored.Status.ShouldBe(RequestStatus.Pending);
    }
}