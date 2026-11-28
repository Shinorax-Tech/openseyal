using System.Net;
using System.Text;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Regularizations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Regularizations;

public class CancelMyRegularizationEndpointTests(SeyalAppFixture app) : RegularizationTestBase(app)
{
    [Fact]
    public async Task OwnerCanCancelAfterExpiryWithoutPermissions()
    {
        var request = await SubmitAsync();
        Clock.Setup(c => c.GetUtcNow()).Returns(new DateTimeOffset(2026, 10, 20, 0, 0, 0, TimeSpan.Zero));
        var client = CreateIdempotentClient(request.ConcurrencyToken);
        client.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        var (http, body) =
            await client.POSTAsync<CancelMyRegularizationEndpoint, RegularizationActionRequest, RegularizationResponse>(
                new() { Id = request.Id, IfMatch = $"\"{request.ConcurrencyToken}\"" });
        http.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.Status.ShouldBe(RequestStatus.Cancelled);
        body.CancelledAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task StaleTokenCannotCancel()
    {
        var request = await SubmitAsync();
        var (http, _) = await CreateIdempotentClient("0")
                            .POSTAsync<CancelMyRegularizationEndpoint, RegularizationActionRequest, EmptyResponse>(
                                new() { Id = request.Id, IfMatch = "\"0\"" });
        http.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        (await FindEntityAsync<AttendanceRegularizationRequest>(request.Id))!.Status.ShouldBe(RequestStatus.Pending);
    }

    [Fact]
    public async Task AnotherEmployeeCannotCancelEvenWithGlobalManage()
    {
        var request = await SubmitAsync();
        var (http, _) =
            await (await CreateApproverClientAsync(request.ConcurrencyToken))
                .POSTAsync<CancelMyRegularizationEndpoint, RegularizationActionRequest, EmptyResponse>(
                    new() { Id = request.Id, IfMatch = $"\"{request.ConcurrencyToken}\"" });
        http.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task MissingIfMatchIsRejected()
    {
        var request = await SubmitAsync();
        var http = await CreateIdempotentClient().PostAsync(
                       $"/api/v1/attendance/regularizations/me/{request.Id}/cancel",
                       new StringContent("{}", Encoding.UTF8, "application/json"));
        http.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}