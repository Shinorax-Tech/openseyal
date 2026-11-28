using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Wfh;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Wfh;

public class CancelMyWfhRequestEndpointTests(SeyalAppFixture app) : WfhTestBase(app)
{
    [Fact]
    public async Task CancellingPendingRequestRefundsReservation()
    {
        var request = await SeedRequestAsync();
        var token = await TokenAsync(request.Id);
        var (response, body) = await CreateIdempotentClient()
                                   .POSTAsync<CancelMyWfhRequestEndpoint, WfhActionRequest, WfhRequestResponse>(
                                       new()
                                           { Id = request.Id, IfMatch = $"\"{token}\"" });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.Status.ShouldBe(RequestStatus.Cancelled);
        var balance = await ExecuteDbContextAsync(db => db.WfhBalances.AsNoTracking()
                                                          .SingleAsync(b => b.EmployeeId == DefaultEmployeeId));
        balance.PendingDays.ShouldBe(0);
    }
}