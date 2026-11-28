using System.Net;
using System.Text.Json;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Common;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Files.Attachments;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;
using File = Seyal.Domain.Entities.File;

namespace Seyal.IntegrationTests.Endpoints.Files.Attachments;

public class GetFilesTests(SeyalAppFixture app) : AttachmentTestBase(app)
{
    [Fact]
    public async Task SelfFileCapabilities_PreserveManagementClaimAndSelfScopeExceptions()
    {
        var file = new File
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
            UploadedById = DefaultEmployeeId, Purpose = FilePurpose.Document, Name = "Self scope"
        };
        await ExecuteDbContextAsync(async db =>
        {
            db.Files.Add(file);
            await db.SaveChangesAsync();
        });
        var client = CreateDocumentScopeClient(AppPermissions.EmployeesManage, false);
        var (_, page) =
            await client.GETAsync<GetFilesEndpoint, GetFilesRequest, Paging<FileResponse>>(
                new() { Filter = $"Id={file.Id}" });
        var row = page.Data.Single();
        row.CanVerify.ShouldBeTrue();
        row.CanReject.ShouldBeTrue();
        row.CanDelete.ShouldBeTrue();
        var (verify, updated) = await client.PATCHAsync<VerifyDocumentEndpoint, VerifyDocumentRequest, FileResponse>(
                                    new()
                                    {
                                        Id = file.Id, IfMatch = $"\"{row.ConcurrencyToken}\"",
                                        Status = VerificationStatus.Verified
                                    });
        verify.StatusCode.ShouldBe(HttpStatusCode.OK);
        updated.CanVerify.ShouldBeFalse();
        updated.CanReject.ShouldBeTrue();
        updated.CanDelete.ShouldBeTrue();
        client.DefaultRequestHeaders.Remove("Idempotency-Key");
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        var (delete, _) = await client.DELETEAsync<DeleteFileEndpoint, DeleteFileRequest, EmptyResponse>(
                              new()
                                  { Id = file.Id, IfMatch = $"\"{updated.ConcurrencyToken}\"" });
        delete.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Theory, InlineData(InvestmentDeclarationStatus.Pending, true),
     InlineData(InvestmentDeclarationStatus.Submitted, false), InlineData(InvestmentDeclarationStatus.Reviewed, false)]
    public async Task TaxProofDeletionCapabilities_AgreeWithDeclarationLock(InvestmentDeclarationStatus status,
                                                                            bool canDelete)
    {
        var file = new File
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, UploadedById = DefaultEmployeeId,
            Name = "Tax proof", Purpose = FilePurpose.TaxProof
        };
        await ExecuteDbContextAsync(async db =>
        {
            db.Files.Add(file);
            db.InvestmentDeclarations.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"), Status = status,
                    Items =
                    [
                        new()
                        {
                            ProofFileId = file.Id, SectionCategory = SectionCategory.Section80C,
                            InvestmentType = InvestmentType.Lic
                        }
                    ]
                });
            await db.SaveChangesAsync();
        });
        var client = CreateIdempotentClient();
        var (_, page) =
            await client.GETAsync<GetFilesEndpoint, GetFilesRequest, Paging<FileResponse>>(
                new() { Filter = $"Id={file.Id}" });
        var row = page.Data.Single();
        row.CanDelete.ShouldBe(canDelete);
        row.DeleteDenialReason.ShouldBe(canDelete ? null : FileActionDenialCode.SubmittedTaxProof);
        var (delete, _) = await client.DELETEAsync<DeleteFileEndpoint, DeleteFileRequest, EmptyResponse>(
                              new()
                                  { Id = file.Id, IfMatch = $"\"{row.ConcurrencyToken}\"" });
        delete.StatusCode.ShouldBe(canDelete ? HttpStatusCode.NoContent : HttpStatusCode.Conflict);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task LinkedLeaveProofCapabilities_UseParentScope_InsteadOfFileBranch(bool manage)
    {
        var branch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Leave owner branch", Code = "LEAVE" };
        var user = new User
        {
            OrganizationId = DefaultOrganizationId, ClerkId = Guid.NewGuid().ToString(),
            Email = $"{Guid.NewGuid():N}@test.com"
        };
        var employee = new Employee
        {
            OrganizationId = DefaultOrganizationId,
            UserId = user.Id,
            JoinedAt = new(2010, 1, 1),
            Assignments =
            [
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = new(2010, 1, 1), BranchId = branch.Id
                }
            ]
        };
        var file = new File
        {
            OrganizationId = DefaultOrganizationId, UploadedById = employee.Id, BranchId = DefaultBranchId,
            BranchName = "HQ file", Name = "Linked proof", Purpose = FilePurpose.LeaveProof
        };
        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(branch);
            db.Users.Add(user);
            db.Employees.Add(employee);
            await db.SaveChangesAsync();
            db.Files.Add(file);
            db.LeaveRequests.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id, ProofId = file.Id,
                    StartDate = new(2026, 1, 1), EndDate = new(2026, 1, 1), TotalDays = 1,
                    Status = RequestStatus.Pending
                });
            await db.SaveChangesAsync();
        });
        var client = CreateIdempotentClient();
        string[] permissions =
            manage ? [AppPermissions.LeavesRead, AppPermissions.LeavesManage] : [AppPermissions.LeavesRead];
        client.DefaultRequestHeaders.Add("X-Test-Permissions", string.Join(',', permissions));
        client.DefaultRequestHeaders.Add(
            "X-Test-PermissionScopes",
            JsonSerializer.Serialize(permissions.Select(p => new PermissionScopeClaim(p, false, [branch.Id]))));
        var (rsp, page) =
            await client.GETAsync<GetFilesEndpoint, GetFilesRequest, Paging<FileResponse>>(
                new() { Filter = $"Id={file.Id}" });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        var row = page.Data.Single();
        row.BranchId.ShouldBe(DefaultBranchId);
        row.CanDelete.ShouldBe(manage);
        row.DeleteDenialReason.ShouldBe(manage ? null : FileActionDenialCode.FileOutsideMutationScope);
        var (delete, _) = await client.DELETEAsync<DeleteFileEndpoint, DeleteFileRequest, EmptyResponse>(
                              new()
                                  { Id = file.Id, IfMatch = $"\"{row.ConcurrencyToken}\"" });
        delete.StatusCode.ShouldBe(manage ? HttpStatusCode.NoContent : HttpStatusCode.NotFound);
    }

    [Theory, InlineData(VerificationStatus.Unverified, true), InlineData(VerificationStatus.Verified, false),
     InlineData(VerificationStatus.Rejected, false)]
    public async Task UploaderCapabilities_AgreeWithDelete_WithoutManagementPermission(VerificationStatus status,
        bool canDelete)
    {
        var file = new File
        {
            OrganizationId = DefaultOrganizationId, UploadedById = DefaultEmployeeId,
            Name = "Uploader file", Purpose = FilePurpose.Document, VerificationStatus = status
        };
        await ExecuteDbContextAsync(async db =>
        {
            db.Files.Add(file);
            await db.SaveChangesAsync();
        });
        var client = CreateIdempotentClient();
        client.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        var (rsp, page) =
            await client.GETAsync<GetFilesEndpoint, GetFilesRequest, Paging<FileResponse>>(
                new() { Filter = $"Id={file.Id}" });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        var row = page.Data.Single();
        row.CanVerify.ShouldBeFalse();
        row.CanReject.ShouldBeFalse();
        row.VerifyDenialReason.ShouldBe(FileActionDenialCode.EmployeesManageRequired);
        row.RejectDenialReason.ShouldBe(row.VerifyDenialReason);
        row.CanDelete.ShouldBe(canDelete);
        row.DeleteDenialReason.ShouldBe(canDelete ? null : FileActionDenialCode.FileAlreadyProcessed);
        var (delete, _) = await client.DELETEAsync<DeleteFileEndpoint, DeleteFileRequest, EmptyResponse>(
                              new()
                                  { Id = file.Id, IfMatch = $"\"{row.ConcurrencyToken}\"" });
        delete.StatusCode.ShouldBe(canDelete ? HttpStatusCode.NoContent : HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task ArchivedFile_HasNoActions_EvenForGlobalManagers()
    {
        var file = new File
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
            UploadedById = DefaultEmployeeId, Purpose = FilePurpose.Document, Name = "Archived",
            DeletedAt = DateTime.UtcNow
        };
        await ExecuteDbContextAsync(async db =>
        {
            db.Files.Add(file);
            await db.SaveChangesAsync();
        });
        var (http, page) = await CreateClient().GETAsync<GetFilesEndpoint, GetFilesRequest, Paging<FileResponse>>(
                               new() { IncludeDeleted = true, Filter = $"Id={file.Id}" });
        (await http.Content.ReadAsStringAsync()).ShouldContain("\"record_deleted\"");
        var row = page.Data.Single();
        row.CanVerify.ShouldBeFalse();
        row.CanReject.ShouldBeFalse();
        row.CanDelete.ShouldBeFalse();
        row.VerifyDenialReason.ShouldBe(FileActionDenialCode.RecordDeleted);
        row.RejectDenialReason.ShouldBe(FileActionDenialCode.RecordDeleted);
        row.DeleteDenialReason.ShouldBe(FileActionDenialCode.RecordDeleted);
    }

    [Theory, InlineData(AppPermissions.EmployeesRead), InlineData(AppPermissions.EmployeesManage)]
    public async Task GetFiles_DirectReportScope_ReturnsOnlyVerifiedEmployeeDocumentsAndSelf(string permission)
    {
        var cases = await SeedDocumentVisibilityAsync();
        using var client = CreateDocumentScopeClient(permission);
        var ids = new List<Guid>();
        var expected = cases.Where(c => c.Visible).Select(c => c.File.Id).ToArray();

        for (var page = 1; page <= (expected.Length + 1) / 2; page++)
        {
            var (rsp, result) = await client.GETAsync<GetFilesEndpoint, GetFilesRequest, Paging<FileResponse>>(
                                    new() { Page = page, PageSize = 2, OrderBy = "Id" });
            rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
            result.Count.ShouldBe(expected.Length);

            foreach (var row in result.Data.Where(f => f.EmployeeId != DefaultEmployeeId))
            {
                row.CanVerify.ShouldBeFalse();
                row.CanReject.ShouldBeFalse();
                row.CanDelete.ShouldBeFalse();
                row.DeleteDenialReason.ShouldBe(FileActionDenialCode.FileOutsideMutationScope);
            }
            ids.AddRange(result.Data.Select(f => f.Id));
        }
        ids.ShouldBe(expected, true);
    }

    [Fact]
    public async Task GetFiles_SupervisorWithoutEmployeeDirectReportGrant_ReturnsOnlySelf()
    {
        var cases = await SeedDocumentVisibilityAsync();
        using var noPermissions = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"));
        using var noScope = CreateDocumentScopeClient(AppPermissions.EmployeesRead, false);
        using var unrelatedScope = CreateDocumentScopeClient(AppPermissions.PayrollRead);

        foreach (var client in new[] { noPermissions, noScope, unrelatedScope })
        {
            var (rsp, result) = await client.GETAsync<GetFilesEndpoint, GetFilesRequest, Paging<FileResponse>>(new());
            rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
            result.Count.ShouldBe(1);
            result.Data.Select(f => f.Id).ShouldBe(
                cases.Where(c => c.File.EmployeeId == DefaultEmployeeId).Select(c => c.File.Id));
        }
    }

    [Fact]
    public async Task GetFiles_WithGlobalPermission_ReturnsAllFiles_AndMapsVerificationFields()
    {
        var emp1Id = Guid.Empty;
        var emp1Name = string.Empty;
        var verifiedTime = DateTime.UtcNow.AddDays(-1);

        await ExecuteDbContextAsync(async db =>
        {
            var emp1 = await db.Employees.Include(e => e.User).FirstAsync();
            emp1Id = emp1.Id;
            emp1Name = emp1.User.FirstName + " " + emp1.User.LastName;

            var otherUser = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c_{Guid.NewGuid():N}", Email = $"u5_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId, FirstName = "Jane", LastName = "Doe"
            };
            db.Users.Add(otherUser);
            var emp2 = new Employee
            {
                UserId = otherUser.Id,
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
            db.Employees.Add(emp2);

            await db.Files.AddRangeAsync(
                new File
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = emp1.Id, UploadedById = emp1.Id,
                    Name = "test1.png",
                    ContentType = "image/png", Purpose = FilePurpose.Document,
                    ExpiryDate = new DateOnly(2031, 1, 15),
                    VerificationStatus = VerificationStatus.Verified,
                    VerifiedById = emp1.Id,
                    VerifiedAt = verifiedTime,
                    VerificationNotes = "Looks good"
                },
                new File
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = emp2.Id, UploadedById = emp2.Id,
                    Name = "test2.pdf",
                    ContentType = "application/pdf", Purpose = FilePurpose.ReimbursementProof,
                    VerificationStatus = VerificationStatus.Unverified
                });
            await db.SaveChangesAsync();
            _ = emp2.Id;
        });

        var client = CreateClient();
        var req = new GetFilesRequest();

        var (rsp, res) = await client.GETAsync<GetFilesEndpoint, GetFilesRequest, Paging<FileResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBeGreaterThanOrEqualTo(2);

        var verifiedDoc = res.Data.FirstOrDefault(f => f.Name == "test1.png");
        verifiedDoc.ShouldNotBeNull();
        verifiedDoc.VerificationStatus.ShouldBe(VerificationStatus.Verified);
        verifiedDoc.CanVerify.ShouldBeFalse();
        verifiedDoc.VerifyDenialReason.ShouldBe(FileActionDenialCode.FileAlreadyVerified);
        verifiedDoc.CanReject.ShouldBeTrue();
        verifiedDoc.RejectDenialReason.ShouldBeNull();
        verifiedDoc.CanDelete.ShouldBeTrue();
        verifiedDoc.DeleteDenialReason.ShouldBeNull();
        verifiedDoc.VerifiedById.ShouldBe(emp1Id);
        verifiedDoc.VerifiedByName.ShouldBe(emp1Name);
        verifiedDoc.VerifiedAt.ShouldNotBeNull();
        verifiedDoc.VerificationNotes.ShouldBe("Looks good");
        verifiedDoc.ExpiryDate.ShouldBe(new DateOnly(2031, 1, 15));

        var unverifiedDoc = res.Data.FirstOrDefault(f => f.Name == "test2.pdf");
        unverifiedDoc.ShouldNotBeNull();
        unverifiedDoc.VerificationStatus.ShouldBe(VerificationStatus.Unverified);
        unverifiedDoc.CanVerify.ShouldBeFalse();
        unverifiedDoc.CanReject.ShouldBeFalse();
        unverifiedDoc.VerifyDenialReason.ShouldBe(FileActionDenialCode.FilePurposeNotVerifiable);
        unverifiedDoc.CanDelete.ShouldBeTrue();
        unverifiedDoc.VerifiedById.ShouldBeNull();
        unverifiedDoc.VerifiedByName.ShouldBeNull();
        unverifiedDoc.VerifiedAt.ShouldBeNull();
        unverifiedDoc.VerificationNotes.ShouldBeNull();
    }

    [Fact]
    public async Task GetFiles_WithoutGlobalPermission_FiltersToSelfWithoutImplicitTeamDocuments()
    {
        var subEmpId = Guid.Empty;
        var unEmpId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var subUserId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = subUserId, ClerkId = $"c_{subUserId:N}", Email = $"sub_file_{subUserId:N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });
            var subEmp = new Employee
            {
                UserId = subUserId,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                Supervisors = [new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId }],
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(subEmp);

            var unUserId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = unUserId, ClerkId = $"c_{unUserId:N}", Email = $"un_file_{unUserId:N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });
            var unEmp = new Employee
            {
                UserId = unUserId,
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
            db.Employees.Add(unEmp);

            await db.Files.AddRangeAsync(
                new File
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    UploadedById = DefaultEmployeeId,
                    Name = "self.png",
                    ContentType = "image/png", Purpose = FilePurpose.Document
                },
                new File
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = subEmp.Id, UploadedById = subEmp.Id,
                    Name = "sub.png",
                    ContentType = "image/png", Purpose = FilePurpose.Document
                },
                new File
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = unEmp.Id, UploadedById = unEmp.Id,
                    Name = "unrelated.png",
                    ContentType = "image/png", Purpose = FilePurpose.Document
                });
            await db.SaveChangesAsync();
            subEmpId = subEmp.Id;
            unEmpId = unEmp.Id;
        });

        var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"));
        var req = new GetFilesRequest();

        var (rsp, res) = await client.GETAsync<GetFilesEndpoint, GetFilesRequest, Paging<FileResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);

        var returnedIds = res.Data.Select(f => f.EmployeeId).ToList();
        returnedIds.ShouldContain(DefaultEmployeeId);
        returnedIds.ShouldNotContain(subEmpId);
        returnedIds.ShouldNotContain(unEmpId);
    }

    [Fact]
    public async Task GetFiles_WithLeavesRead_ReturnsOnlyLeaveProofsOutsidePersonalScope()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var otherUserId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = otherUserId, ClerkId = $"c_{otherUserId:N}", Email = $"file_scope_{otherUserId:N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });
            var otherEmployee = new Employee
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
            db.Employees.Add(otherEmployee);

            await db.Files.AddRangeAsync(
                new File
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    UploadedById = DefaultEmployeeId,
                    Name = "my-id-proof.pdf", ContentType = "application/pdf", Purpose = FilePurpose.IdProof
                },
                new File
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = otherEmployee.Id,
                    UploadedById = otherEmployee.Id,
                    Name = "other-leave-proof.pdf", ContentType = "application/pdf", Purpose = FilePurpose.LeaveProof
                },
                new File
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = otherEmployee.Id,
                    UploadedById = otherEmployee.Id,
                    Name = "other-payslip.pdf", ContentType = "application/pdf", Purpose = FilePurpose.Payslip
                },
                new File
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = otherEmployee.Id,
                    UploadedById = otherEmployee.Id,
                    Name = "other-tax-proof.pdf", ContentType = "application/pdf", Purpose = FilePurpose.TaxProof
                },
                new File
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = otherEmployee.Id,
                    UploadedById = otherEmployee.Id,
                    Name = "other-id-proof.pdf", ContentType = "application/pdf", Purpose = FilePurpose.IdProof
                },
                new File
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = otherEmployee.Id,
                    UploadedById = otherEmployee.Id,
                    Name = "other-reimbursement-proof.pdf", ContentType = "application/pdf",
                    Purpose = FilePurpose.ReimbursementProof
                });
            await db.SaveChangesAsync();
        });

        var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.LeavesRead));
        var (rsp, res) = await client.GETAsync<GetFilesEndpoint, GetFilesRequest, Paging<FileResponse>>(new());

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.Data.Select(f => f.Name).ShouldBe(["my-id-proof.pdf", "other-leave-proof.pdf"], true);
    }
}