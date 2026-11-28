using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.ReimbursementClaims;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.ReimbursementClaims;

public class CreateMyReimbursementClaimTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task Create_ValidPayload_ReturnsCreatedAndAutoGeneratesClaimNumber()
    {
        var componentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var branch = await db.Branches.SingleAsync(b => b.Id == DefaultBranchId);
            branch.Currency = CurrencyCode.USD;
            var component = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = "Books", Status = ComponentStatus.Active,
                MaxLimit = 10000
            };
            db.ReimbursementComponents.Add(component);
            await db.SaveChangesAsync();
            componentId = component.Id;
        });

        var req = new CreateMyReimbursementClaimRequest
        {
            ReimbursementComponentId = componentId,
            ClaimDate = new(2025, 2, 1),
            ClaimedAmount = 1500m,
            Description = "Tech books"
        };

        var client = CreateIdempotentClient();
        var (rsp, res) =
            await client
                .POSTAsync<CreateMyReimbursementClaimEndpoint, CreateMyReimbursementClaimRequest,
                    ReimbursementClaimResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Currency.ShouldBe(CurrencyCode.USD);
        res.Id.ShouldNotBe(Guid.Empty);
        res.ClaimNumber.ShouldStartWith("RC-");
        res.Status.ShouldBe(RequestStatus.Pending);
        res.ClaimedAmount.ShouldBe(1500m);
        res.ApprovedAmount.ShouldBe(0m);
    }

    [Fact]
    public async Task Create_InvalidComponentId_ReturnsBadRequest()
    {
        var req = new CreateMyReimbursementClaimRequest
        {
            ReimbursementComponentId = Guid.NewGuid(), // Does not exist
            ClaimDate = new(2025, 2, 1),
            ClaimedAmount = 1000m
        };

        var client = CreateIdempotentClient();
        var (rsp, _) =
            await client
                .POSTAsync<CreateMyReimbursementClaimEndpoint, CreateMyReimbursementClaimRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Create_InvalidProofFileId_ReturnsBadRequest()
    {
        var componentId = Guid.Empty;
        var otherEmployeeFileId = Guid.NewGuid();
        var otherEmployeeId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
                { OrganizationId = DefaultOrganizationId, DisplayName = "Travel", Status = ComponentStatus.Active };
            db.ReimbursementComponents.Add(component);

            // Create a file belonging to another employee
            var otherUser = new User
            {
                Id = Guid.NewGuid(), ClerkId = Guid.NewGuid().ToString(), Email = $"other_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(otherUser);
            db.Employees.Add(
                new() { Id = otherEmployeeId, UserId = otherUser.Id, OrganizationId = DefaultOrganizationId });

            db.Files.Add(
                new()
                {
                    Id = otherEmployeeFileId, OrganizationId = DefaultOrganizationId, EmployeeId = otherEmployeeId,
                    UploadedById = otherEmployeeId, Name = "Receipt.pdf",
                    Purpose = FilePurpose.ReimbursementProof
                });

            await db.SaveChangesAsync();
            componentId = component.Id;
        });

        var req = new CreateMyReimbursementClaimRequest
        {
            ReimbursementComponentId = componentId,
            ClaimDate = new(2025, 2, 1),
            ClaimedAmount = 1000m,
            ProofFileId = otherEmployeeFileId // Belongs to other employee
        };

        var client = CreateIdempotentClient();
        var (rsp, _) =
            await client
                .POSTAsync<CreateMyReimbursementClaimEndpoint, CreateMyReimbursementClaimRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("missing ownership");
    }

    [Fact]
    public async Task Create_WithWrongFilePurpose_ReturnsBadRequest()
    {
        var componentId = Guid.Empty;
        var wrongPurposeFileId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
                { OrganizationId = DefaultOrganizationId, DisplayName = "Travel", Status = ComponentStatus.Active };
            db.ReimbursementComponents.Add(component);

            // Create a file belonging to the user, but it's marked as a LeaveProof
            db.Files.Add(
                new()
                {
                    Id = wrongPurposeFileId, OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    UploadedById = DefaultEmployeeId, Name = "DoctorNote.pdf",
                    Purpose = FilePurpose.LeaveProof
                });

            await db.SaveChangesAsync();
            componentId = component.Id;
        });

        var req = new CreateMyReimbursementClaimRequest
        {
            ReimbursementComponentId = componentId,
            ClaimDate = new(2025, 2, 1),
            ClaimedAmount = 1000m,
            ProofFileId = wrongPurposeFileId // Wrong purpose
        };

        var client = CreateIdempotentClient();
        var (rsp, _) =
            await client
                .POSTAsync<CreateMyReimbursementClaimEndpoint, CreateMyReimbursementClaimRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("incorrect file purpose");
    }
}