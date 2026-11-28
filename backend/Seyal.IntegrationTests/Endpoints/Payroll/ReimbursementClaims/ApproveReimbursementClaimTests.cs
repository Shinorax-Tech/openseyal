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

public class ApproveReimbursementClaimTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task Approve_ValidClaim_UpdatesStatusAndAmount()
    {
        var claimId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = "Travel", Status = ComponentStatus.Active,
                MaxLimit = 10000m
            };
            db.ReimbursementComponents.Add(component);

            var claim = new ReimbursementClaim
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                ReimbursementComponentId = component.Id,
                ClaimNumber = "RC-123", ClaimDate = new(2025, 1, 1), ClaimedAmount = 5000m,
                Status = RequestStatus.Pending
            };
            db.ReimbursementClaims.Add(claim);
            await db.SaveChangesAsync();

            claimId = claim.Id;
            token = ConcurrencyTokenHelper.ToHeader(claim.xmin);
        });

        token = ConcurrencyTokenHelper.ToHeader(await GetConcurrencyTokenAsync<ReimbursementClaim>(claimId));
        var req = new ApprovalReviewInput { Id = claimId, IfMatch = token, ApprovedAmount = 4500m };
        var client = await CreateApproverClientAsync(token);

        var (rsp, _) =
            await client
                .ReviewAsync<EmptyResponse>(
                    this,
                    ApprovalRequestType.ReimbursementClaim,
                    ApprovalDecision.Approve,
                    false,
                    req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var updated = await FindEntityAsync<ReimbursementClaim>(claimId);
        updated.ShouldNotBeNull();
        updated.Status.ShouldBe(RequestStatus.Approved);
        updated.ApprovedAmount.ShouldBe(4500m);
        updated.ApprovedById.ShouldNotBeNull();
        updated.ApprovedAt.ShouldNotBeNull();
        updated.RejectedAt.ShouldBeNull();

        var updatedBalance = await ExecuteDbContextAsync(async db =>
                                 await db.ReimbursementBalances.AsNoTracking().FirstAsync(b =>
                                     b.EmployeeId == DefaultEmployeeId &&
                                     b.ReimbursementComponentId == updated.ReimbursementComponentId &&
                                     b.FiscalPeriod.StartDate == new DateOnly(2025, 1, 1) &&
                                     b.FiscalPeriod.EndDate == new DateOnly(2025, 1, 31)));
        updatedBalance.ClaimedSoFar.ShouldBe(4500m); // Was 0, added 4500
    }

    [Fact]
    public async Task Approve_AlreadyProcessedClaim_ReturnsConflict()
    {
        var claimId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = "Travel", Status = ComponentStatus.Active,
                MaxLimit = 10000m
            };
            db.ReimbursementComponents.Add(component);

            var claim = new ReimbursementClaim
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                ReimbursementComponentId = component.Id,
                ClaimNumber = "RC-124", ClaimDate = new(2025, 1, 1), ClaimedAmount = 5000m,
                Status = RequestStatus.Approved // Already approved
            };
            db.ReimbursementClaims.Add(claim);

            var balance = new ReimbursementBalance
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                ReimbursementComponentId = component.Id,
                FiscalPeriod = FiscalPeriod.FromMonth(2025, 1), TotalAllotted = 10000m, ClaimedSoFar = 5000m
            };
            db.ReimbursementBalances.Add(balance);
            await db.SaveChangesAsync();
            await SeedCompletedApprovalAsync(db, claim, true);

            claimId = claim.Id;
            token = ConcurrencyTokenHelper.ToHeader(claim.xmin);
        });

        token = ConcurrencyTokenHelper.ToHeader(await GetConcurrencyTokenAsync<ReimbursementClaim>(claimId));
        var req = new ApprovalReviewInput { Id = claimId, IfMatch = token, ApprovedAmount = 5000m };
        var client = await CreateApproverClientAsync(token);

        var (rsp, _) =
            await client
                .ReviewAsync<EmptyResponse>(
                    this,
                    ApprovalRequestType.ReimbursementClaim,
                    ApprovalDecision.Approve,
                    false,
                    req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Approve_AmountGreaterThanClaimed_ReturnsBadRequest()
    {
        var claimId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = "Travel", Status = ComponentStatus.Active,
                MaxLimit = 10000m
            };
            db.ReimbursementComponents.Add(component);

            var claim = new ReimbursementClaim
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                ReimbursementComponentId = component.Id,
                ClaimNumber = "RC-125", ClaimDate = new(2025, 1, 1), ClaimedAmount = 5000m,
                Status = RequestStatus.Pending
            };
            db.ReimbursementClaims.Add(claim);
            await db.SaveChangesAsync();

            claimId = claim.Id;
            token = ConcurrencyTokenHelper.ToHeader(claim.xmin);
        });

        token = ConcurrencyTokenHelper.ToHeader(await GetConcurrencyTokenAsync<ReimbursementClaim>(claimId));
        var req = new ApprovalReviewInput
            { Id = claimId, IfMatch = token, ApprovedAmount = 6000m }; // Greater than 5000m
        var client = await CreateApproverClientAsync(token);

        var (rsp, _) =
            await client
                .ReviewAsync<EmptyResponse>(
                    this,
                    ApprovalRequestType.ReimbursementClaim,
                    ApprovalDecision.Approve,
                    false,
                    req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("greater than the claimed amount");
    }

    [Fact]
    public async Task ApproveClaim_MissingFbpReservation_ReturnsConflict()
    {
        var claimId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = "FBP Travel", Status = ComponentStatus.Active,
                IsFbpComponent = true, MaxLimit = 10000m
            };
            db.ReimbursementComponents.Add(component);

            var claim = new ReimbursementClaim
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                ReimbursementComponentId = component.Id,
                ClaimNumber = "RC-126", ClaimDate = new(2025, 1, 1), ClaimedAmount = 5000m,
                Status = RequestStatus.Pending
            };
            db.ReimbursementClaims.Add(claim);

            // Notice: We do NOT seed a ReimbursementBalance for this period

            await db.SaveChangesAsync();

            claimId = claim.Id;
            token = ConcurrencyTokenHelper.ToHeader(claim.xmin);
        });

        token = ConcurrencyTokenHelper.ToHeader(await GetConcurrencyTokenAsync<ReimbursementClaim>(claimId));
        var req = new ApprovalReviewInput
            { Id = claimId, IfMatch = token, ApprovedAmount = 5000m };
        var client = await CreateApproverClientAsync();
        req.IfMatch = ConcurrencyTokenHelper.ToHeader(await GetApprovalStepTokenAsync(claimId));

        var (rsp, res) =
            await client
                .ReviewAsync<ProblemDetails>(
                    this,
                    ApprovalRequestType.ReimbursementClaim,
                    ApprovalDecision.Approve,
                    false,
                    req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        res.ShouldNotBeNull();
        (await rsp.Content.ReadAsStringAsync()).ShouldContain("reservation balance is unavailable");
    }

    [Fact]
    public async Task ApproveClaim_AllotmentReducedAfterReservation_ReturnsConflict()
    {
        var claimId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = "Travel", Status = ComponentStatus.Active,
                MaxLimit = 10000m
            };
            db.ReimbursementComponents.Add(component);

            var claim = new ReimbursementClaim
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                ReimbursementComponentId = component.Id,
                ClaimNumber = "RC-127", ClaimDate = new(2025, 1, 1), ClaimedAmount = 5000m,
                Status = RequestStatus.Pending
            };
            db.ReimbursementClaims.Add(claim);

            var balance = new ReimbursementBalance
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                ReimbursementComponentId = component.Id,
                FiscalPeriod = FiscalPeriod.FromMonth(2025, 1), TotalAllotted = 7000m,
                ClaimedSoFar = 1000m // Available = 3000m
            };
            db.ReimbursementBalances.Add(balance);
            await db.SaveChangesAsync();

            claimId = claim.Id;
            token = ConcurrencyTokenHelper.ToHeader(claim.xmin);
        });

        await ExecuteDbContextAsync(async db =>
        {
            (await db.ReimbursementBalances.SingleAsync()).TotalAllotted = 4000;
            await db.SaveChangesAsync();
        });
        token = ConcurrencyTokenHelper.ToHeader(await GetConcurrencyTokenAsync<ReimbursementClaim>(claimId));
        var req = new ApprovalReviewInput
            { Id = claimId, IfMatch = token, ApprovedAmount = 3500m }; // Greater than AvailableBalance (3000)
        var client = await CreateApproverClientAsync(token);

        var (rsp, res) =
            await client
                .ReviewAsync<ProblemDetails>(
                    this,
                    ApprovalRequestType.ReimbursementClaim,
                    ApprovalDecision.Approve,
                    false,
                    req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        res.ShouldNotBeNull();
        (await rsp.Content.ReadAsStringAsync()).ShouldContain("available reimbursement balance");
    }
}