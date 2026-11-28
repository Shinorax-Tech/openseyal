using System.Net;
using FastEndpoints;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.Files.Attachments;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;
using Employee = Seyal.Domain.Entities.Employee;
using File = Seyal.Domain.Entities.File;

namespace Seyal.IntegrationTests.Endpoints.Files.Attachments;

public class GetFileDownloadUrlTests(SeyalAppFixture app) : AttachmentTestBase(app)
{
    [Theory, InlineData(AppPermissions.EmployeesRead), InlineData(AppPermissions.EmployeesManage)]
    public async Task GetFileDownloadUrl_DirectReportScope_EnforcesDocumentVisibility(string permission)
    {
        var cases = await SeedDocumentVisibilityAsync();
        using var client = CreateDocumentScopeClient(permission);

        foreach (var (file, visible) in cases)
        {
            var expectedUrl = $"https://storage.test/{file.ObjectKey}";
            App.StorageServiceMock.Setup(s => s.GetPrivateDownloadUrl(file.ObjectKey, TimeSpan.FromMinutes(15)))
               .Returns(expectedUrl);
            var clock = App.Services.GetRequiredService<TimeProvider>();
            var before = clock.GetUtcNow().UtcDateTime;
            var (rsp, result) = await client.GETAsync<GetFileDownloadUrlEndpoint, GetFileDownloadUrlRequest,
                                    FileDownloadUrlResponse>(new() { Id = file.Id });
            rsp.StatusCode.ShouldBe(visible ? HttpStatusCode.OK : HttpStatusCode.NotFound);

            if (visible)
            {
                result.Url.ShouldBe(expectedUrl);
                result.ExpiresAt.ShouldBeInRange(before.AddMinutes(15), clock.GetUtcNow().UtcDateTime.AddMinutes(15));
            }
            App.StorageServiceMock.Verify(
                s => s.GetPrivateDownloadUrl(file.ObjectKey, It.IsAny<TimeSpan>()),
                visible ? Times.Once() : Times.Never());
        }
        var (missing, _) = await client.GETAsync<GetFileDownloadUrlEndpoint, GetFileDownloadUrlRequest,
                               EmptyResponse>(new() { Id = Guid.NewGuid() });
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetFileDownloadUrl_SupervisorWithoutScope_ReturnsNotFound()
    {
        var cases = await SeedDocumentVisibilityAsync();
        var file = cases.First().File;
        using var noScope = CreateDocumentScopeClient(AppPermissions.EmployeesRead, false);
        var (rsp, _) =
            await noScope.GETAsync<GetFileDownloadUrlEndpoint, GetFileDownloadUrlRequest, EmptyResponse>(
                new() { Id = file.Id });
        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        App.StorageServiceMock.Verify(
            s => s.GetPrivateDownloadUrl(It.IsAny<string>(), It.IsAny<TimeSpan>()),
            Times.Never());
    }

    [Fact]
    public async Task GetFileDownloadUrl_OwnFile_ReturnsPresignedUrl()
    {
        var fileId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var file = new File
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "id-proof.png",
                ContentType = "image/png",
                SizeInBytes = 2048,
                FileType = FileType.Image,
                Purpose = FilePurpose.IdProof,
                ObjectKey = "s3-test-key-1"
            };
            db.Files.Add(file);
            await db.SaveChangesAsync();
            fileId = file.Id;
        });

        App.StorageServiceMock
           .Setup(s => s.GetPrivateDownloadUrl("s3-test-key-1", It.IsAny<TimeSpan>()))
           .Returns("https://s3.mock.com/s3-test-key-1?sig=123");

        var client = CreateClient();
        var req = new GetFileDownloadUrlRequest { Id = fileId };

        var (rsp, res) =
            await client.GETAsync<GetFileDownloadUrlEndpoint, GetFileDownloadUrlRequest, FileDownloadUrlResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Url.ShouldBe("https://s3.mock.com/s3-test-key-1?sig=123");
        res.ExpiresAt.ShouldBeGreaterThan(DateTime.UtcNow);
    }

    [Fact]
    public async Task GetFileDownloadUrl_OtherEmployeeFile_WithoutGlobalPermission_ReturnsNotFound()
    {
        var fileId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var targetUserId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = targetUserId, ClerkId = $"c_{targetUserId:N}", Email = $"t3_{targetUserId:N}@test.com",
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
                Name = "receipt.pdf",
                ContentType = "application/pdf",
                SizeInBytes = 1024,
                FileType = FileType.Pdf,
                Purpose = FilePurpose.ReimbursementProof,
                ObjectKey = "s3-test-key-2"
            };
            db.Files.Add(file);
            await db.SaveChangesAsync();
            fileId = file.Id;
        });

        var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"));
        var req = new GetFileDownloadUrlRequest { Id = fileId };

        var (rsp, _) = await client.GETAsync<GetFileDownloadUrlEndpoint, GetFileDownloadUrlRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetFileDownloadUrl_OtherEmployeeReimbursementProof_WithGlobalRead_ReturnsPresignedUrl()
    {
        var fileId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var targetUserId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = targetUserId, ClerkId = $"c_{targetUserId:N}", Email = $"t4_{targetUserId:N}@test.com",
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
                Name = "receipt.pdf",
                ContentType = "application/pdf",
                SizeInBytes = 1024,
                FileType = FileType.Pdf,
                Purpose = FilePurpose.ReimbursementProof,
                ObjectKey = "s3-test-key-3"
            };
            db.Files.Add(file);
            await db.SaveChangesAsync();
            fileId = file.Id;
        });

        App.StorageServiceMock
           .Setup(s => s.GetPrivateDownloadUrl("s3-test-key-3", It.IsAny<TimeSpan>()))
           .Returns("https://s3.mock.com/s3-test-key-3?sig=123");

        var client = CreateClient();
        var req = new GetFileDownloadUrlRequest { Id = fileId };

        var (rsp, res) =
            await client.GETAsync<GetFileDownloadUrlEndpoint, GetFileDownloadUrlRequest, FileDownloadUrlResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Url.ShouldBe("https://s3.mock.com/s3-test-key-3?sig=123");
    }

    [Theory, InlineData(FilePurpose.TaxProof), InlineData(FilePurpose.Payslip)]
    public async Task GetFileDownloadUrl_SubordinateSensitivePayrollFile_WithoutPermission_ReturnsNotFound(
        FilePurpose purpose)
    {
        var fileId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var subordinateUserId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = subordinateUserId, ClerkId = $"c_{subordinateUserId:N}",
                    Email = $"subordinate_download_{subordinateUserId:N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });
            var subordinate = new Employee
            {
                UserId = subordinateUserId,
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
            db.Employees.Add(subordinate);

            var file = new File
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = subordinate.Id, UploadedById = subordinate.Id,
                Name = $"sensitive-{purpose}.pdf", ContentType = "application/pdf", SizeInBytes = 1024,
                FileType = FileType.Pdf, Purpose = purpose, ObjectKey = $"s3-sensitive-{Guid.NewGuid():N}"
            };
            db.Files.Add(file);
            await db.SaveChangesAsync();
            fileId = file.Id;
        });

        var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"));
        var (rsp, _) = await client.GETAsync<GetFileDownloadUrlEndpoint,
                           GetFileDownloadUrlRequest,
                           EmptyResponse>(new() { Id = fileId });

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}