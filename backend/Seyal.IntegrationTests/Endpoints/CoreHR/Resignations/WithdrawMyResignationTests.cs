using System.Net;
using FastEndpoints;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Resignations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Resignations;

public class WithdrawMyResignationTests(SeyalAppFixture app) : ResignationTestBase(app)
{
    [Fact]
    public async Task WithdrawMyResignation_PendingRequest_AllowsResubmission()
    {
        var request = await SubmitAsync();
        var (response, withdrawn) = await CreateIdempotentClient(request.ConcurrencyToken)
                                        .POSTAsync<WithdrawMyResignationEndpoint, WithdrawMyResignationRequest,
                                            ResignationResponse>(new() { Id = request.Id, Reason = "Staying" });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        withdrawn.Status.ShouldBe(ResignationStatus.Withdrawn);
        withdrawn.WithdrawnAt.ShouldNotBeNull();
        (await SubmitAsync()).Id.ShouldNotBe(request.Id);
    }

    [Fact]
    public async Task WithdrawMyResignation_OnLastWorkingDay_ReturnsConflict()
    {
        var request = await ApproveAsync(await SubmitAsync(5));
        SetToday(Today.AddDays(5));
        var (response, _) = await CreateIdempotentClient(request.ConcurrencyToken)
                                .POSTAsync<WithdrawMyResignationEndpoint, WithdrawMyResignationRequest, EmptyResponse>(
                                    new() { Id = request.Id });
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task WithdrawMyResignation_MissingVersion_ReturnsBadRequest()
    {
        var request = await SubmitAsync();
        var (noVersion, _) = await CreateIdempotentClient()
                                 .POSTAsync<WithdrawMyResignationEndpoint, WithdrawMyResignationRequest, EmptyResponse>(
                                     new() { Id = request.Id });
        noVersion.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}