using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;
using Seyal.Features.CoreHR.Resignations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Resignations;

public class RejectResignationWithdrawalTests(SeyalAppFixture app) : ResignationTestBase(app)
{
    [Fact]
    public async Task RejectResignationWithdrawal_ValidRequest_PreservesExitAndAllowsAnotherRequest()
    {
        var approved = await ApproveAsync(await SubmitAsync());
        var (_, pending) = await CreateIdempotentClient(approved.ConcurrencyToken)
                               .POSTAsync<WithdrawMyResignationEndpoint, WithdrawMyResignationRequest,
                                   ResignationResponse>(new() { Id = approved.Id });
        var (response, rejected) = await (await CreateApproverClientAsync(pending.ConcurrencyToken))
                                       .ReviewAsync<ResignationResponse>(
                                           this,
                                           ApprovalRequestType.Resignation,
                                           ApprovalDecision.Reject,
                                           false,
                                           new() { Id = pending.Id, Reason = "Handover completed" });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        rejected.Status.ShouldBe(ResignationStatus.Approved);
        rejected.WithdrawalRejectedReason.ShouldBe("Handover completed");
        var (retry, _) = await CreateIdempotentClient(rejected.ConcurrencyToken)
                             .POSTAsync<WithdrawMyResignationEndpoint, WithdrawMyResignationRequest, EmptyResponse>(
                                 new() { Id = approved.Id });
        retry.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}