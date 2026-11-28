using System.Net;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Files.Attachments;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;
using File = Seyal.Domain.Entities.File;

namespace Seyal.IntegrationTests.Endpoints.Files.Attachments;

public class DeleteFileTests(SeyalAppFixture app) : AttachmentTestBase(app)
{
    [Theory, InlineData(AppPermissions.EmployeesRead), InlineData(AppPermissions.EmployeesManage)]
    public async Task DeleteFile_DirectReportReadAccess_DoesNotAuthorizeMutation(string permission)
    {
        var cases = await SeedDocumentVisibilityAsync();
        var file = cases.First().File;
        using var client = CreateDocumentScopeClient(permission);
        var (rsp, _) = await client.DELETEAsync<DeleteFileEndpoint, DeleteFileRequest, EmptyResponse>(
                           new() { Id = file.Id, IfMatch = $"\"{file.xmin}\"" });
        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var stored = await ExecuteDbContextAsync(db => db.Files.AsNoTracking().SingleAsync(f => f.Id == file.Id));
        stored.VerificationStatus.ShouldBe(VerificationStatus.Verified);
        stored.DeletedAt.ShouldBeNull();
        stored.xmin.ShouldBe(file.xmin);
    }

    [Fact]
    public async Task DeleteFile_OwnFile_SoftDeletesSuccessfully()
    {
        var fileId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var file = new File
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "to-delete.pdf",
                ContentType = "application/pdf",
                SizeInBytes = 500,
                FileType = FileType.Pdf,
                Purpose = FilePurpose.Document,
                ObjectKey = "s3-delete-key",
                VerificationStatus = VerificationStatus.Unverified
            };
            db.Files.Add(file);
            await db.SaveChangesAsync();
            fileId = file.Id;
        });

        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<File>(fileId));
        var req = new DeleteFileRequest { Id = fileId };

        var (rsp, _) = await client.DELETEAsync<DeleteFileEndpoint, DeleteFileRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Verify standard queries filter the soft-deleted entity out
        var activeFile = await FindEntityAsync<File>(fileId);
        activeFile.ShouldBeNull();

        // Verify soft-deleted rows still exist on unfiltered state with DeletedAt populated
        var softDeleted = await FindEntityAsync<File>(fileId, true);
        softDeleted.ShouldNotBeNull();
        softDeleted.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task DeleteFile_LockedReimbursementProof_ReturnsConflict()
    {
        var fileId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var file = new File
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "receipt.pdf",
                ContentType = "application/pdf",
                SizeInBytes = 500,
                FileType = FileType.Pdf,
                Purpose = FilePurpose.ReimbursementProof,
                ObjectKey = "s3-locked-key"
            };
            db.Files.Add(file);

            var reimbComponent = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = "Taxi",
                ReimbursementType = ReimbursementType.MedicalReimbursement
            };
            var reimbursement = new ReimbursementClaim
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                ClaimNumber = $"CLM-{Guid.NewGuid():N}",
                ClaimedAmount = 100,
                Description = "Taxi", ClaimDate = new(2025, 1, 1),
                ProofFile = file,
                Status = RequestStatus.Approved,
                ReimbursementComponent = reimbComponent
            };
            db.ReimbursementComponents.Add(reimbComponent);
            db.ReimbursementClaims.Add(reimbursement);
            await db.SaveChangesAsync();
            fileId = file.Id;
        });

        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<File>(fileId));
        var (_, page) =
            await client.GETAsync<GetFilesEndpoint, GetFilesRequest, Paging<FileResponse>>(
                new() { Filter = $"Id={fileId}" });
        page.Data.Single().CanDelete.ShouldBeFalse();
        page.Data.Single().DeleteDenialReason.ShouldBe(FileActionDenialCode.ProcessedReimbursementProof);
        var req = new DeleteFileRequest { Id = fileId };

        var (rsp, _) = await client.DELETEAsync<DeleteFileEndpoint, DeleteFileRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Cannot delete this file because it is linked to a processed reimbursement.");
    }

    [Fact]
    public async Task DeleteFile_LockedLeaveProof_ReturnsConflict()
    {
        var fileId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var file = new File
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "medical_cert.pdf",
                ContentType = "application/pdf",
                SizeInBytes = 500,
                FileType = FileType.Pdf,
                Purpose = FilePurpose.LeaveProof,
                ObjectKey = "s3-locked-leave-key"
            };
            db.Files.Add(file);

            var leaveRequest = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(6)),
                TotalDays = 2m,
                Type = LeaveType.Earned,
                Status = RequestStatus.Approved,
                Proof = file,
                Reason = "Locked leave request"
            };
            db.LeaveRequests.Add(leaveRequest);
            await db.SaveChangesAsync();
            fileId = file.Id;
        });

        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<File>(fileId));
        var (_, page) =
            await client.GETAsync<GetFilesEndpoint, GetFilesRequest, Paging<FileResponse>>(
                new() { Filter = $"Id={fileId}" });
        page.Data.Single().CanDelete.ShouldBeFalse();
        page.Data.Single().DeleteDenialReason.ShouldBe(FileActionDenialCode.ProcessedLeaveProof);
        var req = new DeleteFileRequest { Id = fileId };

        var (rsp, _) = await client.DELETEAsync<DeleteFileEndpoint, DeleteFileRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Cannot delete this file because it is linked to a processed leave request.");
    }

    [Fact]
    public async Task DeleteFile_OtherEmployeeFile_WithoutPermission_ReturnsNotFound()
    {
        var fileId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var targetUserId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = targetUserId, ClerkId = $"c_{targetUserId:N}", Email = $"t5_{targetUserId:N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });
            var targetEmp = new Employee
            {
                UserId = targetUserId,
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
            db.Employees.Add(targetEmp);

            var file = new File
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = targetEmp.Id,
                UploadedById = targetEmp.Id,
                Name = "their-doc.pdf",
                ContentType = "application/pdf",
                SizeInBytes = 500,
                FileType = FileType.Pdf,
                Purpose = FilePurpose.Document,
                ObjectKey = "s3-forbidden-key"
            };
            db.Files.Add(file);
            await db.SaveChangesAsync();
            fileId = file.Id;
        });

        var concurrencyToken = await GetConcurrencyTokenAsync<File>(fileId);
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
            c.DefaultRequestHeaders.Add("If-Match", $"\"{concurrencyToken}\"");
        });

        var req = new DeleteFileRequest { Id = fileId };

        var (rsp, _) = await client.DELETEAsync<DeleteFileEndpoint, DeleteFileRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeleteFile_OwnVerifiedFile_WithoutPermission_ReturnsConflict()
    {
        var fileId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var file = new File
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "verified-doc.pdf",
                ContentType = "application/pdf",
                SizeInBytes = 500,
                FileType = FileType.Pdf,
                Purpose = FilePurpose.Contract,
                ObjectKey = "s3-verified-key",
                VerificationStatus = VerificationStatus.Verified
            };
            db.Files.Add(file);
            await db.SaveChangesAsync();
            fileId = file.Id;
        });

        var concurrencyToken = await GetConcurrencyTokenAsync<File>(fileId);
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
            c.DefaultRequestHeaders.Add("If-Match", $"\"{concurrencyToken}\"");
        });

        var req = new DeleteFileRequest { Id = fileId };

        var (rsp, _) = await client.DELETEAsync<DeleteFileEndpoint, DeleteFileRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Cannot delete this file because it has already been processed by HR.");
    }

    [Fact]
    public async Task DeleteFile_OwnVerifiedFile_WithGlobalPermission_Succeeds()
    {
        var fileId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var file = new File
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "hr-deleting-verified-doc.pdf",
                ContentType = "application/pdf",
                SizeInBytes = 500,
                FileType = FileType.Pdf,
                Purpose = FilePurpose.Contract,
                ObjectKey = "s3-hr-verified-key",
                VerificationStatus = VerificationStatus.Verified
            };
            db.Files.Add(file);
            await db.SaveChangesAsync();
            fileId = file.Id;
        });

        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<File>(fileId));

        var req = new DeleteFileRequest { Id = fileId };

        var (rsp, _) = await client.DELETEAsync<DeleteFileEndpoint, DeleteFileRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }
}