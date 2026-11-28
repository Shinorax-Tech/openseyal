using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Files.Attachments;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;
using File = Seyal.Domain.Entities.File;

namespace Seyal.IntegrationTests.Endpoints.Files.Attachments;

public class BatchVerifyDocumentTests(SeyalAppFixture app) : AttachmentTestBase(app)
{
    [Theory, InlineData(VerificationStatus.Verified), InlineData(VerificationStatus.Rejected)]
    public async Task BatchVerify_AllEmployeePurposes_PreservesPartialSuccess(VerificationStatus status)
    {
        var files = new List<File>();
        await ExecuteDbContextAsync(async db =>
        {
            foreach (var purpose in EmployeePurposes.Concat(
                         new[]
                         {
                             FilePurpose.LeaveProof, FilePurpose.ReimbursementProof, FilePurpose.Payslip,
                             FilePurpose.TaxProof
                         }))
            {
                var file = new File
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    UploadedById = DefaultEmployeeId,
                    Name = $"{purpose}.pdf", Purpose = purpose
                };
                files.Add(file);
                db.Files.Add(file);
            }
            await db.SaveChangesAsync();
        });
        using var client = CreateIdempotentClient();
        var request = new BatchVerifyDocumentRequest
        {
            Items = files.Select(f => new BatchVerifyDocumentItem
            {
                Id = f.Id, IfMatch = f.xmin.ToString(), Status = status, VerificationNotes = "Reviewed"
            }).ToList()
        };
        var (rsp, result) = await client.PATCHAsync<BatchVerifyDocumentEndpoint, BatchVerifyDocumentRequest,
                                BatchOperationResponse>(request);
        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        result.TotalProcessed.ShouldBe(12);
        result.Successful.Select(s => s.Index).ShouldBe(Enumerable.Range(0, 8));
        result.Failed.Select(f => f.Index).ShouldBe(Enumerable.Range(8, 4));
        result.Failed.ShouldAllBe(f => f.Status == 409);
        var stored = await ExecuteDbContextAsync(db => db.Files.AsNoTracking().ToListAsync());

        foreach (var original in files)
        {
            var file = stored.Single(f => f.Id == original.Id);

            if (EmployeePurposes.Contains(file.Purpose))
            {
                file.VerificationStatus.ShouldBe(status);
                file.VerifiedById.ShouldBe(DefaultEmployeeId);
                file.VerifiedAt.ShouldNotBeNull();
                file.VerificationNotes.ShouldBe("Reviewed");
                file.xmin.ShouldNotBe(original.xmin);
            }
            else
            {
                file.VerificationStatus.ShouldBe(VerificationStatus.Unverified);
                file.xmin.ShouldBe(original.xmin);
            }
        }
    }

    [Theory, InlineData(AppPermissions.EmployeesRead), InlineData(AppPermissions.EmployeesManage)]
    public async Task BatchVerifyDocument_DirectReportReadAccess_DoesNotAuthorizeMutation(string permission)
    {
        var cases = await SeedDocumentVisibilityAsync();
        var file = cases.First().File;
        using var client = CreateDocumentScopeClient(permission);
        var (rsp, result) =
            await client.PATCHAsync<BatchVerifyDocumentEndpoint, BatchVerifyDocumentRequest, BatchOperationResponse>(
                new()
                {
                    Items =
                    [
                        new()
                        {
                            Id = file.Id, IfMatch = $"\"{file.xmin}\"", Status = VerificationStatus.Rejected,
                            VerificationNotes = "Denied"
                        }
                    ]
                });

        if (permission == AppPermissions.EmployeesRead)
            rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        else
        {
            rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
            result.Successful.ShouldBeEmpty();
            result.Failed.ShouldHaveSingleItem().Status.ShouldBe(404);
        }
        var stored = await ExecuteDbContextAsync(db => db.Files.AsNoTracking().SingleAsync(f => f.Id == file.Id));
        stored.VerificationStatus.ShouldBe(VerificationStatus.Verified);
        stored.DeletedAt.ShouldBeNull();
        stored.xmin.ShouldBe(file.xmin);
    }

    [Fact]
    public async Task BatchVerify_MixedScenarios_ReturnsPartialSuccess()
    {
        var f1Id = Guid.Empty;
        var f1Xmin = string.Empty;
        var f2Id = Guid.Empty;
        var f2Xmin = string.Empty;
        var f3Id = Guid.Empty;
        var f3Xmin = string.Empty;
        var f4Id = Guid.Empty;
        var f4Xmin = string.Empty;
        var f5Id = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var f1Valid = new File
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "f1.pdf", Purpose = FilePurpose.IdProof, VerificationStatus = VerificationStatus.Unverified
            };
            var f2Reject = new File
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "f2.pdf", Purpose = FilePurpose.Contract, VerificationStatus = VerificationStatus.Unverified
            };
            var f3BadPurpose = new File
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "f3.pdf", Purpose = FilePurpose.ReimbursementProof,
                VerificationStatus = VerificationStatus.Unverified
            };
            var f4Verified = new File
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "f4.pdf", Purpose = FilePurpose.Document, VerificationStatus = VerificationStatus.Verified
            };
            var f5Concurrency = new File
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "f5.pdf", Purpose = FilePurpose.Document, VerificationStatus = VerificationStatus.Unverified
            };

            await db.Files.AddRangeAsync(f1Valid, f2Reject, f3BadPurpose, f4Verified, f5Concurrency);
            await db.SaveChangesAsync();

            f1Id = f1Valid.Id;
            f1Xmin = $"\"{f1Valid.xmin}\"";
            f2Id = f2Reject.Id;
            f2Xmin = $"\"{f2Reject.xmin}\"";
            f3Id = f3BadPurpose.Id;
            f3Xmin = $"\"{f3BadPurpose.xmin}\"";
            f4Id = f4Verified.Id;
            f4Xmin = $"\"{f4Verified.xmin}\"";
            f5Id = f5Concurrency.Id;
        });

        var client = CreateIdempotentClient();

        var req = new BatchVerifyDocumentRequest
        {
            Items =
            [
                new() { Id = f1Id, IfMatch = f1Xmin, Status = VerificationStatus.Verified },
                new()
                {
                    Id = f2Id, IfMatch = f2Xmin, Status = VerificationStatus.Rejected,
                    VerificationNotes = "Missing signature"
                },
                new() { Id = f3Id, IfMatch = f3Xmin, Status = VerificationStatus.Verified },
                new() { Id = f4Id, IfMatch = f4Xmin, Status = VerificationStatus.Verified },
                new() { Id = f5Id, IfMatch = "\"999999\"", Status = VerificationStatus.Verified }
            ]
        };

        var (rsp, res) = await client
                             .PATCHAsync<BatchVerifyDocumentEndpoint, BatchVerifyDocumentRequest,
                                 BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(5);
        res.Successful.Count.ShouldBe(2);
        res.Failed.Count.ShouldBe(3);

        res.Successful.ShouldContain(s => s.Index == 0 && s.Status == 200);
        res.Successful.ShouldContain(s => s.Index == 1 && s.Status == 200);

        var failPurpose = res.Failed.First(f => f.Index == 2);
        failPurpose.Status.ShouldBe(409);

        var failState = res.Failed.First(f => f.Index == 3);
        failState.Status.ShouldBe(409);

        var failConcurrency = res.Failed.First(f => f.Index == 4);
        failConcurrency.Status.ShouldBe(412);

        var dbF1 = await ExecuteDbContextAsync(async verifyDb => await verifyDb.Files.FirstAsync(f => f.Id == f1Id));
        dbF1.VerificationStatus.ShouldBe(VerificationStatus.Verified);
        dbF1.VerifiedById.ShouldBe(DefaultEmployeeId);

        var dbF2 = await ExecuteDbContextAsync(async verifyDb => await verifyDb.Files.FirstAsync(f => f.Id == f2Id));
        dbF2.VerificationStatus.ShouldBe(VerificationStatus.Rejected);
        dbF2.VerificationNotes.ShouldBe("Missing signature");

        var dbF5 = await ExecuteDbContextAsync(async verifyDb => await verifyDb.Files.FirstAsync(f => f.Id == f5Id));
        dbF5.VerificationStatus.ShouldBe(VerificationStatus.Unverified);
    }

    [Fact]
    public async Task BatchVerify_WithoutPermission_ReturnsForbidden()
    {
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });

        var req = new BatchVerifyDocumentRequest
        {
            Items =
            [
                new() { Id = Guid.NewGuid(), IfMatch = "\"123\"", Status = VerificationStatus.Verified }
            ]
        };

        var (rsp, _) = await client
                           .PATCHAsync<BatchVerifyDocumentEndpoint, BatchVerifyDocumentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task BatchVerify_RejectWithoutNotes_ReturnsBadRequestInFailedArray()
    {
        var f1Id = Guid.Empty;
        var f1Xmin = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var f1 = new File
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "f1.pdf", Purpose = FilePurpose.Document, VerificationStatus = VerificationStatus.Unverified
            };
            db.Files.Add(f1);
            await db.SaveChangesAsync();
            f1Id = f1.Id;
            f1Xmin = $"\"{f1.xmin}\"";
        });

        var client = CreateIdempotentClient();

        var req = new BatchVerifyDocumentRequest
        {
            Items =
            [
                new() { Id = f1Id, IfMatch = f1Xmin, Status = VerificationStatus.Rejected, VerificationNotes = "" }
            ]
        };

        var (rsp, res) = await client
                             .PATCHAsync<BatchVerifyDocumentEndpoint, BatchVerifyDocumentRequest,
                                 BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.Successful.ShouldBeEmpty();
        res.Failed.Count.ShouldBe(1);

        var fail = res.Failed.First();
        fail.Status.ShouldBe(400);
        fail.Errors["verificationNotes"].First().ShouldContain("Notes are required");
    }
}