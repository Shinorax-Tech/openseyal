using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Approvals;

public class GetApproversPreviewTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task Preview_UnavailableApproverReportsErrorWithoutReservations()
    {
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Employees.SingleAsync(e => e.Id == DefaultApproverId)).Status = EmployeeStatus.Inactive;
            await db.SaveChangesAsync();
        });
        var (http, result) = await CreateClient()
                                 .GETAsync<GetApproversPreviewEndpoint, GetApproversPreviewRequest,
                                     ApproversPreviewResponse>(new() { RequestType = ApprovalRequestType.Leave });
        http.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.WillAutoApprove.ShouldBeFalse();
        result.Errors.Count.ShouldBe(1);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.ApprovalRounds.CountAsync()).ShouldBe(0);
            (await db.LeaveBalances.AsNoTracking().SingleAsync()).PendingDays.ShouldBe(0);
        });
    }
}