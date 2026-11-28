using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;
using Seyal.Features.CoreHR.Resignations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Resignations;

public class ApproveResignationWithdrawalParallelTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task ResignationWithdrawal_UsesANewParallelRoundBeforeClearingExit()
    {
        var request = await SubmitAsync(ApprovalRequestType.Resignation);
        var submissionApprovalId = await CurrentApprovalIdAsync(ApprovalRequestType.Resignation, request.Id);
        (await DecideAsync(ApprovalRequestType.Resignation, request.Id, request.Token))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await DecideAsync(
             ApprovalRequestType.Resignation,
             request.Id,
             await TokenAsync(ApprovalRequestType.Resignation, request.Id),
             true)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var token = await TokenAsync(ApprovalRequestType.Resignation, request.Id);
        var (withdrawHttp, withdrawal) = await CreateIdempotentClient()
                                             .POSTAsync<WithdrawMyResignationEndpoint, WithdrawMyResignationRequest,
                                                 ResignationResponse>(
                                                 new()
                                                 {
                                                     Id = request.Id,
                                                     IfMatch = $"\"{token}\"",
                                                     Reason = "Staying with the organization"
                                                 });
        withdrawHttp.StatusCode.ShouldBe(HttpStatusCode.OK, await withdrawHttp.Content.ReadAsStringAsync());
        withdrawal.Status.ShouldBe(ResignationStatus.WithdrawalPending);
        withdrawal.CurrentApprovalId.ShouldNotBe(submissionApprovalId);
        var (detailHttp, detail) = await Reviewer()
                                       .GETAsync<GetApprovalDetailEndpoint, ApprovalIdRequest, ApprovalDetailResponse>(
                                           new() { ApprovalId = withdrawal.CurrentApprovalId!.Value });
        detailHttp.StatusCode.ShouldBe(HttpStatusCode.OK, await detailHttp.Content.ReadAsStringAsync());
        detail.Purpose.ShouldBe(ApprovalPurpose.Withdrawal);
        detail.DecisionFields.ShouldNotContain(f => f.Key.StartsWith("terms."));
        withdrawal.ApprovalSteps.Count.ShouldBe(4);
        var (firstHttp, first) = await Reviewer()
                                     .ReviewAsync<ResignationResponse>(
                                         this,
                                         ApprovalRequestType.Resignation,
                                         ApprovalDecision.Approve,
                                         false,
                                         new()
                                         {
                                             Id = request.Id,
                                             IfMatch = $"\"{withdrawal.ConcurrencyToken}\""
                                         });
        firstHttp.StatusCode.ShouldBe(HttpStatusCode.OK, await firstHttp.Content.ReadAsStringAsync());
        first.Status.ShouldBe(ResignationStatus.WithdrawalPending);
        var (lastHttp, last) = await Reviewer(true)
                                   .ReviewAsync<ResignationResponse>(
                                       this,
                                       ApprovalRequestType.Resignation,
                                       ApprovalDecision.Approve,
                                       false,
                                       new()
                                       {
                                           Id = request.Id,
                                           IfMatch = $"\"{first.ConcurrencyToken}\""
                                       });
        lastHttp.StatusCode.ShouldBe(HttpStatusCode.OK, await lastHttp.Content.ReadAsStringAsync());
        last.Status.ShouldBe(ResignationStatus.Withdrawn);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Employees.AsNoTracking().SingleAsync(e => e.Id == DefaultEmployeeId)).ExitDate.ShouldBeNull();
            (await db.EmployeeSeparations.CountAsync()).ShouldBe(0);
            (await db.ApprovalRounds.CountAsync()).ShouldBe(2);
        });
    }
}