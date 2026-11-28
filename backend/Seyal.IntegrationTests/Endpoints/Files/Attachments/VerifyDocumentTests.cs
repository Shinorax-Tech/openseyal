using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.Files.Attachments;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;
using File = Seyal.Domain.Entities.File;

namespace Seyal.IntegrationTests.Endpoints.Files.Attachments;

public class VerifyDocumentTests(SeyalAppFixture app) : AttachmentTestBase(app)
{
    [Theory, InlineData(AppPermissions.EmployeesRead), InlineData(AppPermissions.EmployeesManage)]
    public async Task VerifyDocument_DirectReportReadAccess_DoesNotAuthorizeMutation(string permission)
    {
        var cases = await SeedDocumentVisibilityAsync();
        var file = cases.First().File;
        using var client = CreateDocumentScopeClient(permission);
        var (rsp, _) = await client.PATCHAsync<VerifyDocumentEndpoint, VerifyDocumentRequest, EmptyResponse>(
                           new()
                           {
                               Id = file.Id, IfMatch = $"\"{file.xmin}\"", Status = VerificationStatus.Rejected,
                               VerificationNotes = "Denied"
                           });
        rsp.StatusCode.ShouldBe(
            permission == AppPermissions.EmployeesRead ? HttpStatusCode.Forbidden : HttpStatusCode.NotFound);
        var stored = await ExecuteDbContextAsync(db => db.Files.AsNoTracking().SingleAsync(f => f.Id == file.Id));
        stored.VerificationStatus.ShouldBe(VerificationStatus.Verified);
        stored.DeletedAt.ShouldBeNull();
        stored.xmin.ShouldBe(file.xmin);
    }

    [Theory, InlineData(FilePurpose.Contract), InlineData(FilePurpose.IdProof), InlineData(FilePurpose.Document),
     InlineData(FilePurpose.AddressProof), InlineData(FilePurpose.EducationalCertificate),
     InlineData(FilePurpose.ExperienceLetter), InlineData(FilePurpose.OfferLetter), InlineData(FilePurpose.Other)]
    public async Task Verify_ValidDocument_UpdatesStateSuccessfully(FilePurpose purpose)
    {
        var fileId = Guid.Empty;
        var xminHeader = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var file = new File
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "passport.png",
                ContentType = "image/png",
                Purpose = purpose,
                VerificationStatus = VerificationStatus.Unverified
            };
            db.Files.Add(file);
            await db.SaveChangesAsync();
            fileId = file.Id;
            xminHeader = $"\"{file.xmin}\"";
        });

        var client = CreateIdempotentClient(xminHeader);
        var req = new VerifyDocumentRequest
        {
            Id = fileId,
            IfMatch = xminHeader,
            Status = VerificationStatus.Verified
        };

        var (rsp, response) = await client.PATCHAsync<VerifyDocumentEndpoint, VerifyDocumentRequest, FileResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.ShouldNotBeNull();
        response!.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        response.CanVerify.ShouldBeFalse();
        response.VerifyDenialReason.ShouldBe(FileActionDenialCode.FileAlreadyVerified);
        response.CanReject.ShouldBeTrue();
        response.RejectDenialReason.ShouldBeNull();
        response.CanDelete.ShouldBeTrue();
        response.DeleteDenialReason.ShouldBeNull();
        response.ConcurrencyToken.ShouldNotBe(xminHeader.Trim('"'));

        var updatedFile = await ExecuteDbContextAsync(async verifyDb =>
                              await verifyDb.Files.AsNoTracking().FirstAsync(f => f.Id == fileId));

        updatedFile.VerificationStatus.ShouldBe(VerificationStatus.Verified);
        updatedFile.VerifiedById.ShouldBe(DefaultEmployeeId);
        updatedFile.VerifiedAt.ShouldNotBeNull();
        updatedFile.VerificationNotes.ShouldBeNull();

        using var staleClient = CreateIdempotentClient(xminHeader);
        var (stale, _) = await staleClient.PATCHAsync<VerifyDocumentEndpoint, VerifyDocumentRequest, EmptyResponse>(
                             new()
                             {
                                 Id = fileId, IfMatch = xminHeader, Status = VerificationStatus.Rejected,
                                 VerificationNotes = "Stale"
                             });
        stale.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        var unchanged = await ExecuteDbContextAsync(db => db.Files.AsNoTracking().SingleAsync(f => f.Id == fileId));
        unchanged.VerificationStatus.ShouldBe(VerificationStatus.Verified);
        unchanged.xmin.ShouldBe(updatedFile.xmin);
    }

    [Theory, InlineData(FilePurpose.Contract), InlineData(FilePurpose.IdProof), InlineData(FilePurpose.Document),
     InlineData(FilePurpose.AddressProof), InlineData(FilePurpose.EducationalCertificate),
     InlineData(FilePurpose.ExperienceLetter), InlineData(FilePurpose.OfferLetter), InlineData(FilePurpose.Other)]
    public async Task Reject_ValidDocument_WithNotes_UpdatesStateSuccessfully(FilePurpose purpose)
    {
        var fileId = Guid.Empty;
        var xminHeader = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var file = new File
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "contract.pdf",
                ContentType = "application/pdf",
                Purpose = purpose,
                VerificationStatus = VerificationStatus.Unverified
            };
            db.Files.Add(file);
            await db.SaveChangesAsync();
            fileId = file.Id;
            xminHeader = $"\"{file.xmin}\"";
        });

        var client = CreateIdempotentClient(xminHeader);
        var req = new VerifyDocumentRequest
        {
            Id = fileId,
            IfMatch = xminHeader,
            Status = VerificationStatus.Rejected,
            VerificationNotes = "Image is too blurry to read."
        };

        var (rsp, response) = await client.PATCHAsync<VerifyDocumentEndpoint, VerifyDocumentRequest, FileResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.ShouldNotBeNull();
        response!.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();

        var updatedFile = await ExecuteDbContextAsync(async verifyDb =>
                              await verifyDb.Files.AsNoTracking().FirstAsync(f => f.Id == fileId));

        updatedFile.VerificationStatus.ShouldBe(VerificationStatus.Rejected);
        updatedFile.VerifiedById.ShouldBe(DefaultEmployeeId);
        updatedFile.VerifiedAt.ShouldNotBeNull();
        updatedFile.VerificationNotes.ShouldBe("Image is too blurry to read.");
    }

    [Fact]
    public async Task Verify_RejectWithoutNotes_ReturnsBadRequest()
    {
        var fileId = Guid.Empty;
        var xminHeader = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var file = new File
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "contract.pdf",
                Purpose = FilePurpose.Contract
            };
            db.Files.Add(file);
            await db.SaveChangesAsync();
            fileId = file.Id;
            xminHeader = $"\"{file.xmin}\"";
        });

        var client = CreateIdempotentClient(xminHeader);
        var req = new VerifyDocumentRequest
        {
            Id = fileId,
            IfMatch = xminHeader,
            Status = VerificationStatus.Rejected,
            VerificationNotes = ""
        };

        var (rsp, _) = await client.PATCHAsync<VerifyDocumentEndpoint, VerifyDocumentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var resText = await rsp.Content.ReadAsStringAsync();
        resText.ShouldContain("Notes are required when rejecting a document.");
    }

    [Theory, InlineData(FilePurpose.LeaveProof), InlineData(FilePurpose.ReimbursementProof),
     InlineData(FilePurpose.Payslip), InlineData(FilePurpose.TaxProof)]
    public async Task Verify_InvalidPurpose_ReturnsConflict(FilePurpose purpose)
    {
        var fileId = Guid.Empty;
        var xminHeader = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var file = new File
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "receipt.pdf",
                Purpose = purpose
            };
            db.Files.Add(file);
            await db.SaveChangesAsync();
            fileId = file.Id;
            xminHeader = $"\"{file.xmin}\"";
        });

        var client = CreateIdempotentClient(xminHeader);
        var req = new VerifyDocumentRequest
        {
            Id = fileId,
            IfMatch = xminHeader,
            Status = VerificationStatus.Verified
        };

        var (rsp, _) = await client.PATCHAsync<VerifyDocumentEndpoint, VerifyDocumentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var resText = await rsp.Content.ReadAsStringAsync();
        resText.ShouldContain("cannot be verified via this endpoint");
    }

    [Fact]
    public async Task Verify_AlreadyVerified_ReturnsConflict()
    {
        var fileId = Guid.Empty;
        var xminHeader = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var file = new File
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "doc.pdf",
                Purpose = FilePurpose.Document,
                VerificationStatus = VerificationStatus.Verified
            };
            db.Files.Add(file);
            await db.SaveChangesAsync();
            fileId = file.Id;
            xminHeader = $"\"{file.xmin}\"";
        });

        var client = CreateIdempotentClient(xminHeader);
        var req = new VerifyDocumentRequest
        {
            Id = fileId,
            IfMatch = xminHeader,
            Status = VerificationStatus.Verified
        };

        var (rsp, _) = await client.PATCHAsync<VerifyDocumentEndpoint, VerifyDocumentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var resText = await rsp.Content.ReadAsStringAsync();
        resText.ShouldContain("This document is already marked as Verified");
    }

    [Fact]
    public async Task Verify_WithoutPermission_ReturnsForbidden()
    {
        var fileId = Guid.Empty;
        var xminHeader = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var file = new File
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "doc.pdf",
                Purpose = FilePurpose.Document
            };
            db.Files.Add(file);
            await db.SaveChangesAsync();
            fileId = file.Id;
            xminHeader = $"\"{file.xmin}\"";
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
            c.DefaultRequestHeaders.TryAddWithoutValidation("If-Match", xminHeader);
        });

        var req = new VerifyDocumentRequest
        {
            Id = fileId,
            IfMatch = xminHeader,
            Status = VerificationStatus.Verified
        };

        var (rsp, _) = await client.PATCHAsync<VerifyDocumentEndpoint, VerifyDocumentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}