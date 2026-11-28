using System.Net;
using Microsoft.EntityFrameworkCore;
using Moq;
using Seyal.Domain.Entities.Approvals;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Regularizations;

public class ApproveRegularizationDelayedReviewTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task TimelyRegularizationRemainsActionableWhenManagersReviewLater()
    {
        var request = await SubmitAsync(ApprovalRequestType.AttendanceRegularization);
        Mock.Get(SeyalAppFixture.TimeProviderDictionary[TestExecutionId])
            .Setup(c => c.GetUtcNow())
            .Returns(
                new DateTimeOffset(
                    2026,
                    10,
                    23,
                    15,
                    0,
                    0,
                    TimeSpan.Zero));
        (await DecideAsync(ApprovalRequestType.AttendanceRegularization, request.Id, request.Token)).StatusCode
            .ShouldBe(HttpStatusCode.OK);
        var final = await DecideAsync(
                        ApprovalRequestType.AttendanceRegularization,
                        request.Id,
                        await TokenAsync(ApprovalRequestType.AttendanceRegularization, request.Id),
                        true);
        final.StatusCode.ShouldBe(HttpStatusCode.OK, await final.Content.ReadAsStringAsync());
        await ExecuteDbContextAsync(async db => (await db.AttendanceSessions.CountAsync()).ShouldBe(1));
    }
}