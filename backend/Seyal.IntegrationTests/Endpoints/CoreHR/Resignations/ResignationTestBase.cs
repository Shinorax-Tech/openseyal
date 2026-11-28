using System.Net;
using FastEndpoints;
using Moq;
using Seyal.Domain.Entities.Approvals;
using Seyal.Features.Approvals;
using Seyal.Features.CoreHR.Resignations;
using Seyal.IntegrationTests.Setup;
using Shouldly;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Resignations;

public abstract class ResignationTestBase(SeyalAppFixture app) : SeyalTestBase(app)
{
    protected static readonly DateOnly Today = new(2026, 10, 15);
    protected override bool SeedApprovalConfiguration => true;

    protected override async ValueTask SetupAsync()
    {
        SetToday(Today);
        await base.SetupAsync();
    }

    protected void SetToday(DateOnly date)
    {
        var clock = new Mock<TimeProvider>();
        clock.Setup(c => c.GetUtcNow()).Returns(new DateTimeOffset(date.ToDateTime(new(12, 0)), TimeSpan.Zero));
        SeyalAppFixture.TimeProviderDictionary[TestExecutionId] = clock.Object;
    }

    protected async Task<ResignationResponse> SubmitAsync(int days = 30)
    {
        var (response, result) = await CreateIdempotentClient()
                                     .POSTAsync<CreateMyResignationEndpoint, CreateMyResignationRequest,
                                         ResignationResponse>(
                                         new()
                                         {
                                             RequestedLastWorkingDay = Today.AddDays(days), Reason = "New opportunity",
                                             EmployeeComments = "Handover planned"
                                         });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        response.Headers.ETag.ShouldNotBeNull();
        response.Headers.Location.ShouldNotBeNull();

        return result;
    }

    protected async Task<ResignationResponse> ApproveAsync(ResignationResponse request, bool waive = false)
    {
        var (response, result) = await (await CreateApproverClientAsync(request.ConcurrencyToken))
                                     .ReviewAsync<ResignationResponse>(
                                         this,
                                         ApprovalRequestType.Resignation,
                                         ApprovalDecision.Approve,
                                         false,
                                         new()
                                             { Id = request.Id, WaiveNoticeShortfall = waive });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());

        return result;
    }
}