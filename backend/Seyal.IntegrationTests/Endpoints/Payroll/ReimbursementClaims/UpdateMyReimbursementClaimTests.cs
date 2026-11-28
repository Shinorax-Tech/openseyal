using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.ReimbursementClaims;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.ReimbursementClaims;

public class UpdateMyReimbursementClaimTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task Update_PendingClaim_UpdatesSuccessfully()
    {
        var claimId = Guid.Empty;
        var componentId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = "Internet", Status = ComponentStatus.Active,
                MaxLimit = 10000
            };
            db.ReimbursementComponents.Add(component);

            var claim = new ReimbursementClaim
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                ReimbursementComponentId = component.Id,
                ClaimNumber = "RC-UPD1", ClaimDate = new(2025, 1, 1), ClaimedAmount = 5000m,
                Description = "Old",
                Status = RequestStatus.Pending
            };
            db.ReimbursementClaims.Add(claim);
            await db.SaveChangesAsync();

            claimId = claim.Id;
            componentId = component.Id;
            token = ConcurrencyTokenHelper.ToHeader(claim.xmin);
        });

        token = ConcurrencyTokenHelper.ToHeader(await GetConcurrencyTokenAsync<ReimbursementClaim>(claimId));
        var req = new UpdateMyReimbursementClaimRequest
        {
            Id = claimId, IfMatch = token,
            ReimbursementComponentId = componentId,
            ClaimDate = new(2025, 1, 1),
            ClaimedAmount = 6000m,
            Description = "Updated description"
        };
        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client
                .PATCHAsync<UpdateMyReimbursementClaimEndpoint, UpdateMyReimbursementClaimRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var updated = await FindEntityAsync<ReimbursementClaim>(claimId);
        updated.ShouldNotBeNull();
        updated.ClaimedAmount.ShouldBe(6000m);
        updated.Description.ShouldBe("Updated description");
        updated.ClaimDate.ShouldBe(new(2025, 1, 1));
    }

    [Fact]
    public async Task Update_ApprovedClaim_ReturnsConflict()
    {
        var claimId = Guid.Empty;
        var componentId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = "Internet", Status = ComponentStatus.Active,
                MaxLimit = 10000
            };
            db.ReimbursementComponents.Add(component);

            var claim = new ReimbursementClaim
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                ReimbursementComponentId = component.Id,
                ClaimNumber = "RC-UPD2", ClaimDate = new(2025, 1, 1), ClaimedAmount = 5000m,
                Status = RequestStatus.Approved // Approved, cannot be modified
            };
            db.ReimbursementClaims.Add(claim);
            await db.SaveChangesAsync();

            claimId = claim.Id;
            componentId = component.Id;
            token = ConcurrencyTokenHelper.ToHeader(claim.xmin);
        });

        var req = new UpdateMyReimbursementClaimRequest
        {
            Id = claimId, IfMatch = token, ReimbursementComponentId = componentId, ClaimedAmount = 6000m,
            ClaimDate = new(2025, 1, 1)
        };
        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client
                .PATCHAsync<UpdateMyReimbursementClaimEndpoint, UpdateMyReimbursementClaimRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Update_WithForeignFileId_ReturnsBadRequest()
    {
        var claimId = Guid.Empty;
        var componentId = Guid.Empty;
        var otherFileId = Guid.NewGuid();
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = "Internet", Status = ComponentStatus.Active,
                MaxLimit = 10000
            };
            db.ReimbursementComponents.Add(component);

            var otherUserId = Guid.NewGuid();
            var otherEmployeeId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = otherUserId, ClerkId = Guid.NewGuid().ToString(), Email = $"other_{Guid.NewGuid():N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });
            db.Employees.Add(
                new()
                {
                    Id = otherEmployeeId,
                    UserId = otherUserId,
                    OrganizationId = DefaultOrganizationId,
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                        }
                    ]
                });
            db.Files.Add(
                new()
                {
                    Id = otherFileId, OrganizationId = DefaultOrganizationId, EmployeeId = otherEmployeeId,
                    UploadedById = otherEmployeeId, Name = "foreign.jpg",
                    Purpose = FilePurpose.ReimbursementProof
                });

            var claim = new ReimbursementClaim
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                ReimbursementComponentId = component.Id,
                ClaimNumber = "RC-UPD3", ClaimDate = new(2025, 1, 1), ClaimedAmount = 5000m,
                Status = RequestStatus.Pending
            };
            db.ReimbursementClaims.Add(claim);
            await db.SaveChangesAsync();

            claimId = claim.Id;
            componentId = component.Id;
            token = ConcurrencyTokenHelper.ToHeader(claim.xmin);
        });

        token = ConcurrencyTokenHelper.ToHeader(await GetConcurrencyTokenAsync<ReimbursementClaim>(claimId));
        var req = new UpdateMyReimbursementClaimRequest
        {
            Id = claimId, IfMatch = token, ReimbursementComponentId = componentId,
            ClaimDate = new(2025, 1, 1), ClaimedAmount = 6000m,
            ProofFileId = otherFileId // Does not belong to the user
        };
        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client
                .PATCHAsync<UpdateMyReimbursementClaimEndpoint, UpdateMyReimbursementClaimRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("missing ownership");
    }

    [Fact]
    public async Task Update_WithWrongFilePurpose_ReturnsBadRequest()
    {
        var claimId = Guid.Empty;
        var componentId = Guid.Empty;
        var wrongPurposeFileId = Guid.NewGuid();
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = "Internet", Status = ComponentStatus.Active,
                MaxLimit = 10000
            };
            db.ReimbursementComponents.Add(component);

            db.Files.Add(
                new()
                {
                    Id = wrongPurposeFileId, OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    UploadedById = DefaultEmployeeId, Name = "Leave.jpg",
                    Purpose = FilePurpose.LeaveProof
                });

            var claim = new ReimbursementClaim
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                ReimbursementComponentId = component.Id,
                ClaimNumber = "RC-UPD4", ClaimDate = new(2025, 1, 1), ClaimedAmount = 5000m,
                Status = RequestStatus.Pending
            };
            db.ReimbursementClaims.Add(claim);
            await db.SaveChangesAsync();

            claimId = claim.Id;
            componentId = component.Id;
            token = ConcurrencyTokenHelper.ToHeader(claim.xmin);
        });

        token = ConcurrencyTokenHelper.ToHeader(await GetConcurrencyTokenAsync<ReimbursementClaim>(claimId));
        var req = new UpdateMyReimbursementClaimRequest
        {
            Id = claimId, IfMatch = token, ReimbursementComponentId = componentId,
            ClaimDate = new(2025, 1, 1), ClaimedAmount = 6000m,
            ProofFileId = wrongPurposeFileId // Wrong purpose
        };
        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client
                .PATCHAsync<UpdateMyReimbursementClaimEndpoint, UpdateMyReimbursementClaimRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("incorrect file purpose");
    }

    [Fact]
    public async Task Update_ChangingExpenseDate_ReturnsConflictAndPreservesAttribution()
    {
        var claim = await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
                { OrganizationId = DefaultOrganizationId, DisplayName = "Expense" };
            var record = new ReimbursementClaim
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                ReimbursementComponent = component, ClaimDate = new(2025, 1, 1), ClaimedAmount = 100,
                Status = RequestStatus.Pending
            };
            db.ReimbursementClaims.Add(record);
            await db.SaveChangesAsync();

            return record;
        });
        var token = ConcurrencyTokenHelper.ToHeader(claim.xmin);
        var (response, _) = await CreateIdempotentClient(token)
                                .PATCHAsync<UpdateMyReimbursementClaimEndpoint, UpdateMyReimbursementClaimRequest,
                                    EmptyResponse>(
                                    new()
                                    {
                                        Id = claim.Id, IfMatch = token,
                                        ReimbursementComponentId = claim.ReimbursementComponentId,
                                        ClaimDate = new(2025, 1, 5), ClaimedAmount = 200, Description = "Changed date"
                                    });
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var stored =
            await ExecuteDbContextAsync(db => db.ReimbursementClaims.AsNoTracking().SingleAsync(r => r.Id == claim.Id));
        stored.ClaimDate.ShouldBe(claim.ClaimDate);
        stored.ClaimedAmount.ShouldBe(claim.ClaimedAmount);
        stored.BranchId.ShouldBe(claim.BranchId);
    }
}