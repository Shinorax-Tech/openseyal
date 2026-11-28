using System.Net;
using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;
using Seyal.Features.Attendance.Regularizations;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Regularizations;

public class RejectRegularizationEndpointTests(SeyalAppFixture app) : RegularizationTestBase(app)
{
    [Fact]
    public async Task RejectionCapturesActorAndReasonWithoutAttendanceChanges()
    {
        var request = await SubmitAsync();
        var (http, body) =
            await (await CreateApproverClientAsync(request.ConcurrencyToken))
                .ReviewAsync<RegularizationResponse>(
                    this,
                    ApprovalRequestType.AttendanceRegularization,
                    ApprovalDecision.Reject,
                    false,
                    new()
                    {
                        Id = request.Id, IfMatch = $"\"{request.ConcurrencyToken}\"", Reason = "Incorrect date"
                    });
        http.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.Status.ShouldBe(RequestStatus.Rejected);
        body.RejectedById.ShouldNotBeNull();
        body.RejectedAt.ShouldNotBeNull();
        body.RejectedReason.ShouldBe("Incorrect date");
        (await ExecuteDbContextAsync(db => db.AttendanceSessions.CountAsync())).ShouldBe(0);
    }

    [Fact]
    public async Task EmptyReasonIsRejected()
    {
        var request = await SubmitAsync();
        var (http, _) = await CreateIdempotentClient(request.ConcurrencyToken)
                            .ReviewAsync<EmptyResponse>(
                                this,
                                ApprovalRequestType.AttendanceRegularization,
                                ApprovalDecision.Reject,
                                false,
                                new() { Id = request.Id, IfMatch = $"\"{request.ConcurrencyToken}\"" });
        http.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task BranchManagerCannotRejectSelf()
    {
        var request = await SubmitAsync();
        var client = CreateIdempotentClient(request.ConcurrencyToken);
        client.DefaultRequestHeaders.Add(
            "X-Test-PermissionScopes",
            JsonSerializer.Serialize(
                new[] { new PermissionScopeClaim(AppPermissions.AttendanceManage, false, [DefaultBranchId]) }));
        var (http, _) =
            await client.ReviewAsync<EmptyResponse>(
                this,
                ApprovalRequestType.AttendanceRegularization,
                ApprovalDecision.Reject,
                false,
                new() { Id = request.Id, IfMatch = $"\"{request.ConcurrencyToken}\"", Reason = "Cancel this" });
        http.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}