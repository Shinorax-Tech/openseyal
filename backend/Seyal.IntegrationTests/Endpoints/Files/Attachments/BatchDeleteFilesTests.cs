using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Files.Attachments;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;
using File = Seyal.Domain.Entities.File;

namespace Seyal.IntegrationTests.Endpoints.Files.Attachments;

public class BatchDeleteFilesTests(SeyalAppFixture app) : AttachmentTestBase(app)
{
    [Theory, InlineData(AppPermissions.EmployeesRead), InlineData(AppPermissions.EmployeesManage)]
    public async Task BatchDeleteFiles_DirectReportReadAccess_DoesNotAuthorizeMutation(string permission)
    {
        var cases = await SeedDocumentVisibilityAsync();
        var file = cases.First().File;
        using var client = CreateDocumentScopeClient(permission);
        var (rsp, result) =
            await client.POSTAsync<BatchDeleteFilesEndpoint, BatchDeleteFilesRequest, BatchOperationResponse>(
                new() { Items = [new() { Id = file.Id, IfMatch = $"\"{file.xmin}\"" }] });
        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        result.Successful.ShouldBeEmpty();
        result.Failed.ShouldHaveSingleItem().Status.ShouldBe(404);
        var stored = await ExecuteDbContextAsync(db => db.Files.AsNoTracking().SingleAsync(f => f.Id == file.Id));
        stored.VerificationStatus.ShouldBe(VerificationStatus.Verified);
        stored.DeletedAt.ShouldBeNull();
        stored.xmin.ShouldBe(file.xmin);
    }

    [Fact]
    public async Task BatchDeleteFiles_MixedSuccess_ReturnsPartialStatus()
    {
        var fileOwnedId = Guid.Empty;
        var fileLockedId = Guid.Empty;
        var fileOtherId = Guid.Empty;
        var fileVerifiedId = Guid.Empty;
        var fileLeaveLockedId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            // File 1: Owned by current user, unverified standard document (Should Succeed)
            var fileOwned = new File
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "f1.pdf", ContentType = "application/pdf", Purpose = FilePurpose.Document,
                VerificationStatus = VerificationStatus.Unverified
            };

            // File 2: Locked reimbursement proof (Should Fail 409)
            var fileLocked = new File
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "f2.pdf", ContentType = "application/pdf", Purpose = FilePurpose.ReimbursementProof
            };
            var reimbComponent = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = "Batch Delete Meals",
                ReimbursementType = ReimbursementType.MedicalReimbursement
            };
            var reimbursement = new ReimbursementClaim
            {
                OrganizationId = DefaultOrganizationId, ClaimDate = new(2025, 1, 1), EmployeeId = DefaultEmployeeId,
                ClaimedAmount = 50, Description = "Meals",
                ProofFile = fileLocked, Status = RequestStatus.Approved,
                ReimbursementComponent = reimbComponent
            };

            // File 3: Owned by another user (Should Fail 404)
            var otherUserId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = otherUserId, ClerkId = $"c_{otherUserId:N}", Email = $"t6_{otherUserId:N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });
            var otherEmp = new Employee
            {
                UserId = otherUserId,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(otherEmp);

            var fileOther = new File
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = otherEmp.Id, UploadedById = otherEmp.Id,
                Name = "f3.pdf", ContentType = "application/pdf", Purpose = FilePurpose.Document
            };

            // File 4: Owned by current user, but verified by HR (Should Fail 409)
            var fileVerified = new File
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "f4.pdf", ContentType = "application/pdf", Purpose = FilePurpose.IdProof,
                VerificationStatus = VerificationStatus.Verified
            };

            // File 5: Locked leave request proof (Should Fail 409)
            var fileLeaveLocked = new File
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "f5_leave.pdf", ContentType = "application/pdf", Purpose = FilePurpose.LeaveProof
            };
            var leaveRequest = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow), TotalDays = 1m, Type = LeaveType.Sick,
                Proof = fileLeaveLocked, Status = RequestStatus.Approved
            };

            await db.Files.AddRangeAsync(fileOwned, fileLocked, fileOther, fileVerified, fileLeaveLocked);
            db.ReimbursementComponents.Add(reimbComponent);
            db.ReimbursementClaims.Add(reimbursement);
            db.LeaveRequests.Add(leaveRequest);
            await db.SaveChangesAsync();

            fileOwnedId = fileOwned.Id;
            fileLockedId = fileLocked.Id;
            fileOtherId = fileOther.Id;
            fileVerifiedId = fileVerified.Id;
            fileLeaveLockedId = fileLeaveLocked.Id;
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });

        var req = new BatchDeleteFilesRequest
        {
            Items =
            [
                new() { Id = fileOwnedId, IfMatch = await GetConcurrencyTokenAsync<File>(fileOwnedId) },
                new() { Id = fileLockedId, IfMatch = await GetConcurrencyTokenAsync<File>(fileLockedId) },
                new() { Id = fileOtherId, IfMatch = await GetConcurrencyTokenAsync<File>(fileOtherId) },
                new() { Id = fileVerifiedId, IfMatch = await GetConcurrencyTokenAsync<File>(fileVerifiedId) },
                new() { Id = fileLeaveLockedId, IfMatch = await GetConcurrencyTokenAsync<File>(fileLeaveLockedId) }
            ]
        };

        var (rsp, res) =
            await client.POSTAsync<BatchDeleteFilesEndpoint, BatchDeleteFilesRequest, BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(5);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(4);

        res.Successful.First().Index.ShouldBe(0);

        var failLocked = res.Failed.First(f => f.Index == 1);
        failLocked.Status.ShouldBe(409);

        var failHidden = res.Failed.First(f => f.Index == 2);
        failHidden.Status.ShouldBe(404);

        var failVerified = res.Failed.First(f => f.Index == 3);
        failVerified.Status.ShouldBe(409);
        failVerified.Errors["State"].First().ShouldContain("processed by HR");

        var failLeaveLocked = res.Failed.First(f => f.Index == 4);
        failLeaveLocked.Status.ShouldBe(409);
        failLeaveLocked.Errors["State"].First().ShouldContain("proof attached to a processed leave request");

        // Verify state strictly matches the soft-delete verification checklist
        var deletedFile = await FindEntityAsync<File>(fileOwnedId);
        deletedFile.ShouldBeNull();

        var softDeletedFile = await FindEntityAsync<File>(fileOwnedId, true);
        softDeletedFile.ShouldNotBeNull();
        softDeletedFile.DeletedAt.ShouldNotBeNull();

        // Locked/Foreign entities remain active
        (await FindEntityAsync<File>(fileLockedId)).ShouldNotBeNull();
        (await FindEntityAsync<File>(fileOtherId, true)).ShouldNotBeNull();
        (await FindEntityAsync<File>(fileVerifiedId)).ShouldNotBeNull();
        (await FindEntityAsync<File>(fileLeaveLockedId)).ShouldNotBeNull();
    }
}