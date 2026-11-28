using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Common;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;
using Seyal.Features.Common;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.ReimbursementClaims;

public class RejectReimbursementClaimTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task Reject_ValidClaim_UpdatesStatus()
    {
        var claimId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
                { OrganizationId = DefaultOrganizationId, DisplayName = "Travel", Status = ComponentStatus.Active };
            db.ReimbursementComponents.Add(component);

            var claim = new ReimbursementClaim
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                ReimbursementComponentId = component.Id,
                ClaimNumber = "RC-REJ1", ClaimDate = new(2025, 1, 1), ClaimedAmount = 5000m,
                Status = RequestStatus.Pending
            };
            db.ReimbursementClaims.Add(claim);
            await db.SaveChangesAsync();

            claimId = claim.Id;
            token = ConcurrencyTokenHelper.ToHeader(claim.xmin);
        });

        var req = new ApprovalReviewInput { Id = claimId, IfMatch = token, Reason = "Declined" };
        var client = await CreateApproverClientAsync();
        req.IfMatch = ConcurrencyTokenHelper.ToHeader(await GetApprovalStepTokenAsync(claimId));

        var (rsp, _) =
            await client
                .ReviewAsync<EmptyResponse>(
                    this,
                    ApprovalRequestType.ReimbursementClaim,
                    ApprovalDecision.Reject,
                    false,
                    req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var rejected = await FindEntityAsync<ReimbursementClaim>(claimId);
        rejected.ShouldNotBeNull();
        rejected.Status.ShouldBe(RequestStatus.Rejected);
        rejected.RejectedById.ShouldNotBeNull();
        rejected.RejectedAt.ShouldNotBeNull();
        rejected.RejectedReason.ShouldBe("Declined");
        rejected.ApprovedAt.ShouldBeNull();
    }

    [Fact]
    public async Task Reject_AlreadyRejectedClaim_ReturnsConflict()
    {
        var claimId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
                { OrganizationId = DefaultOrganizationId, DisplayName = "Travel", Status = ComponentStatus.Active };
            db.ReimbursementComponents.Add(component);

            var claim = new ReimbursementClaim
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                ReimbursementComponentId = component.Id,
                ClaimNumber = "RC-REJ2", ClaimDate = new(2025, 1, 1), ClaimedAmount = 5000m,
                Status = RequestStatus.Rejected // Already rejected
            };
            db.ReimbursementClaims.Add(claim);
            await db.SaveChangesAsync();
            await SeedCompletedApprovalAsync(db, claim, false);

            claimId = claim.Id;
            token = ConcurrencyTokenHelper.ToHeader(claim.xmin);
        });

        var req = new ApprovalReviewInput { Id = claimId, IfMatch = token, Reason = "Declined" };
        var client = await CreateApproverClientAsync(token);

        var (rsp, _) =
            await client
                .ReviewAsync<EmptyResponse>(
                    this,
                    ApprovalRequestType.ReimbursementClaim,
                    ApprovalDecision.Reject,
                    false,
                    req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Reject_ApprovedClaim_ReturnsConflictAndPreservesBalance()
    {
        var claimId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
                { OrganizationId = DefaultOrganizationId, DisplayName = "Travel", Status = ComponentStatus.Active };
            db.ReimbursementComponents.Add(component);

            var claim = new ReimbursementClaim
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                ReimbursementComponentId = component.Id,
                ClaimNumber = "RC-REJ3", ClaimDate = new(2025, 1, 1), ClaimedAmount = 5000m,
                ApprovedAmount = 4500m, Status = RequestStatus.Approved
            };
            db.ReimbursementClaims.Add(claim);

            db.ReimbursementBalances.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    ReimbursementComponentId = component.Id,
                    FiscalPeriod = FiscalPeriod.FromMonth(2025, 1), TotalAllotted = 10000m, ClaimedSoFar = 4500m
                });
            await db.SaveChangesAsync();
            await SeedCompletedApprovalAsync(db, claim, true);

            claimId = claim.Id;
            token = ConcurrencyTokenHelper.ToHeader(claim.xmin);
        });

        var req = new ApprovalReviewInput { Id = claimId, IfMatch = token, Reason = "Declined" };
        var client = await CreateApproverClientAsync(token);

        var (rsp, _) =
            await client
                .ReviewAsync<EmptyResponse>(
                    this,
                    ApprovalRequestType.ReimbursementClaim,
                    ApprovalDecision.Reject,
                    false,
                    req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var balance = await ExecuteDbContextAsync(async db =>
                          await db.ReimbursementBalances.FirstOrDefaultAsync(b => b.EmployeeId == DefaultEmployeeId));
        balance.ShouldNotBeNull();
        balance.ClaimedSoFar.ShouldBe(4500m);
    }
}