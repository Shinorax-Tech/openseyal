using System.Net;
using FastEndpoints;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Sessions;
using Seyal.Features.Attendance.Wfh;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Wfh;

public class GetMyWfhRequestEndpointTests(SeyalAppFixture app) : WfhTestBase(app)
{
    [Fact]
    public async Task ApprovedRequestIsVisibleAndNoShowRemainsPendingInRealtime()
    {
        var request = await SeedRequestAsync(RequestStatus.Approved);
        var (response, body) = await CreateClient()
                                   .GETAsync<GetMyWfhRequestEndpoint, WfhIdRequest, WfhRequestResponse>(
                                       new() { Id = request.Id });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.Status.ShouldBe(RequestStatus.Approved);
        response.Headers.ETag?.Tag.ShouldBe($"\"{body.ConcurrencyToken}\"");
        var (todayResponse, today) = await CreateClient()
                                         .GETAsync<GetTodayAttendanceEndpoint, TodayAttendanceResponse>();
        todayResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        today.IsApprovedWfh.ShouldBeTrue();
        today.Status.ShouldBe(AttendanceStatus.Pending);
    }
}