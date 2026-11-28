using System.Net;
using System.Text;
using System.Text.Json;
using FastEndpoints;
using Gridify;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Moq;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Domain.Enums;
using Seyal.Features.Files.Attachments;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;
using File = Seyal.Domain.Entities.File;

namespace Seyal.IntegrationTests.Endpoints.Files.Attachments;

public class EmployeeDocumentChecklistTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private static async Task<List<EmployeeDocumentChecklistItem>> ChecklistAsync(HttpClient client)
    {
        var (response, items) =
            await client.GETAsync<GetMyDocumentChecklistEndpoint, List<EmployeeDocumentChecklistItem>>();
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return items;
    }

    private async Task<Guid> RequirementAsync(Guid? branch = null,
                                              CandidateFileFormats formats = CandidateFileFormats.Pdf)
        => await ExecuteDbContextAsync(async db =>
        {
            var requirement = new BranchDocumentRequirement
            {
                OrganizationId = DefaultOrganizationId, BranchId = branch, Name = $"Proof {Guid.NewGuid():N}",
                IsMandatory = true, AllowedFileTypes = formats, MaxFileSizeMb = 1
            };
            db.BranchDocumentRequirements.Add(requirement);
            await db.SaveChangesAsync();

            return requirement.Id;
        });

    private static UploadFileRequest Upload(Guid requirementId, byte[]? bytes = null)
    {
        var stream = new MemoryStream(bytes ?? Encoding.ASCII.GetBytes("%PDF-1.7 test document"));

        return new()
        {
            RequirementId = requirementId, Purpose = FilePurpose.Document,
            File = new FormFile(stream, 0, stream.Length, "File", "proof.pdf")
                { Headers = new HeaderDictionary(), ContentType = "application/pdf" }
        };
    }

    private HttpClient SelfClient()
        => CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });

    [Fact]
    public async Task DirectEmployee_SeesMissingRequirements_AndCanUploadWithoutManagePermission()
    {
        var requirementId = await RequirementAsync();
        using var client = SelfClient();
        var missing = await ChecklistAsync(client);
        var item = missing!.ShouldHaveSingleItem();
        item.Requirement.Id.ShouldBe(requirementId);
        item.Requirement.IsMandatory.ShouldBeTrue();
        item.CurrentUpload.ShouldBeNull();
        item.CanUpload.ShouldBeTrue();
        App.StorageServiceMock.Setup(s => s.UploadPrivateAsync(
            It.IsAny<string>(),
            It.IsAny<Stream>(),
            It.IsAny<string>(),
            It.IsAny<CancellationToken>())).ReturnsAsync("employee-proof");
        var (response, file) =
            await client.POSTAsync<UploadFileEndpoint, UploadFileRequest, FileResponse>(Upload(requirementId), true);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        file.RequirementId.ShouldBe(requirementId);
        file.RequirementName.ShouldBe(item.Requirement.Name);
        file.UploadedById.ShouldBe(DefaultEmployeeId);
        var checklist = await ChecklistAsync(client);
        item = checklist!.ShouldHaveSingleItem();
        item.CurrentUpload!.Id.ShouldBe(file.Id);
        item.CurrentUpload.VerificationStatus.ShouldBe(VerificationStatus.Unverified);
        item.MeetsCurrentConstraints.ShouldBeTrue();
        item.CanUpload.ShouldBeFalse();
        using var hr = CreateClient();
        var (listResponse, list) = await hr.GETAsync<GetFilesEndpoint, GetFilesRequest, Paging<FileResponse>>(new());
        listResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        list.Data.Single(f => f.Id == file.Id).RequirementName.ShouldBe(item.Requirement.Name);
        await ExecuteDbContextAsync(async db =>
        {
            var rule = await db.BranchDocumentRequirements.SingleAsync(r => r.Id == requirementId);
            rule.AllowedFileTypes = CandidateFileFormats.Image;
            await db.SaveChangesAsync();
        });
        var changed = await ChecklistAsync(client);
        changed![0].CurrentUpload!.Id.ShouldBe(file.Id);
        changed[0].MeetsCurrentConstraints.ShouldBeFalse();

        // Restore formats before testing the pending-upload conflict.
        await ExecuteDbContextAsync(async db =>
        {
            var rule = await db.BranchDocumentRequirements.SingleAsync(r => r.Id == requirementId);
            rule.AllowedFileTypes = CandidateFileFormats.Pdf;
            await db.SaveChangesAsync();
        });
        using var duplicate = SelfClient();
        var (conflict, _) =
            await duplicate.POSTAsync<UploadFileEndpoint, UploadFileRequest, FileResponse>(Upload(requirementId), true);
        conflict.StatusCode.ShouldBe((HttpStatusCode)428);
        using var pendingReplacement = SelfClient();
        var pendingReq = Upload(requirementId);
        pendingReq.IfMatch = $"\"{file.ConcurrencyToken}\"";
        var (pending, _) =
            await pendingReplacement.POSTAsync<UploadFileEndpoint, UploadFileRequest, FileResponse>(pendingReq, true);
        pending.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Theory, InlineData("spoof"), InlineData("size"), InlineData("format"), InlineData("fallback"),
     InlineData("foreign")]
    public async Task InvalidRequirementUpload_IsRejectedBeforeStorage(string scenario)
    {
        var requirementId = await RequirementAsync(
                                formats: scenario == "format" ? CandidateFileFormats.Image : CandidateFileFormats.Pdf);
        if (scenario == "fallback")
            await RequirementAsync(DefaultBranchId);
        if (scenario == "foreign")
            requirementId = Guid.NewGuid();
        using var client = SelfClient();
        var bytes = scenario switch
        {
            "spoof" => new byte[32],
            "size" => new byte[1024 * 1024 + 1],
            _ => null
        };
        var (response, _) =
            await client.POSTAsync<UploadFileEndpoint, UploadFileRequest, FileResponse>(
                Upload(requirementId, bytes),
                true);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        App.StorageServiceMock.Verify(
            s => s.UploadPrivateAsync(
                It.IsAny<string>(),
                It.IsAny<Stream>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task RejectedReplacement_RequiresCurrentVersion_AndPreservesReviewHistory()
    {
        var requirementId = await RequirementAsync(DefaultBranchId);
        var old = await ExecuteDbContextAsync(async db =>
        {
            var file = new File
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                RequirementId = requirementId, RequirementName = "Proof", Purpose = FilePurpose.Document,
                Name = "old.pdf", FileType = FileType.Pdf, VerificationStatus = VerificationStatus.Rejected,
                VerificationNotes = "Unreadable", VerifiedById = DefaultEmployeeId, VerifiedAt = DateTime.UtcNow
            };
            db.Files.Add(file);
            await db.SaveChangesAsync();

            return file;
        });
        App.StorageServiceMock.Setup(s => s.UploadPrivateAsync(
            It.IsAny<string>(),
            It.IsAny<Stream>(),
            It.IsAny<string>(),
            It.IsAny<CancellationToken>())).ReturnsAsync("replacement");
        using var client = SelfClient();
        var before = await ChecklistAsync(client);
        before![0].CurrentUpload!.VerificationNotes.ShouldBe("Unreadable");
        before[0].CanUpload.ShouldBeTrue();
        var req = Upload(requirementId);
        req.IfMatch = "\"0\"";
        var (stale, _) = await client.POSTAsync<UploadFileEndpoint, UploadFileRequest, FileResponse>(req, true);
        stale.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        using var replace = SelfClient();
        req = Upload(requirementId);
        req.IfMatch = $"\"{old.xmin}\"";
        var (response, file) = await replace.POSTAsync<UploadFileEndpoint, UploadFileRequest, FileResponse>(req, true);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        file.Id.ShouldNotBe(old.Id);
        file.VerificationStatus.ShouldBe(VerificationStatus.Unverified);
        file.VerificationNotes.ShouldBeNull();
        var archived = await ExecuteDbContextAsync(db
                           => db.Files.IgnoreQueryFilters(["SoftDelete"]).AsNoTracking()
                                .SingleAsync(f => f.Id == old.Id));
        archived.DeletedAt.ShouldNotBeNull();
        archived.VerificationNotes.ShouldBe("Unreadable");
        archived.VerifiedById.ShouldBe(DefaultEmployeeId);
    }

    [Theory, InlineData(true, false, false), InlineData(false, false, false), InlineData(false, true, false),
     InlineData(true, false, true)]
    public async Task HrUploadAndChecklist_EnforceEmployeeScope(bool authorized, bool departmentScope, bool readOnly)
    {
        var target = await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                OrganizationId = DefaultOrganizationId, ClerkId = Guid.NewGuid().ToString(),
                Email = $"{Guid.NewGuid():N}@test.com"
            };
            var employee = new Employee
            {
                OrganizationId = DefaultOrganizationId, User = user, Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, EffectiveFrom = default
                    }
                ]
            };
            db.Employees.Add(employee);
            await db.SaveChangesAsync();

            return employee.Id;
        });
        var requirementId = await RequirementAsync(DefaultBranchId);
        var permission = readOnly ? AppPermissions.EmployeesRead : AppPermissions.EmployeesManage;
        using var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-Permissions", permission);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[]
                    {
                        new PermissionScopeClaim(
                            permission,
                            false,
                            departmentScope ? [] : [authorized ? DefaultBranchId : Guid.NewGuid()],
                            departmentScope ? [Guid.NewGuid()] : [])
                    }));
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });
        var (get, rows) =
            await client
                .GETAsync<GetEmployeeDocumentChecklistEndpoint, GetEmployeeDocumentChecklistRequest,
                    List<EmployeeDocumentChecklistItem>>(new() { EmployeeId = target });
        get.StatusCode.ShouldBe(authorized ? HttpStatusCode.OK : HttpStatusCode.NotFound);
        if (authorized)
            rows.ShouldHaveSingleItem().CanUpload.ShouldBe(!readOnly);
        App.StorageServiceMock.Setup(s => s.UploadPrivateAsync(
            It.IsAny<string>(),
            It.IsAny<Stream>(),
            It.IsAny<string>(),
            It.IsAny<CancellationToken>())).ReturnsAsync("hr-proof");
        var req = Upload(requirementId);
        req.EmployeeId = target;
        var (response, file) = await client.POSTAsync<UploadFileEndpoint, UploadFileRequest, FileResponse>(req, true);
        response.StatusCode.ShouldBe(
            readOnly ? HttpStatusCode.Forbidden : authorized ? HttpStatusCode.OK : HttpStatusCode.NotFound);

        if (authorized && !readOnly)
        {
            file.EmployeeId.ShouldBe(target);
            file.UploadedById.ShouldBe(DefaultEmployeeId);
        }
    }
}