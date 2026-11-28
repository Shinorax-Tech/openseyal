using System.Net;
using FastEndpoints;
using Microsoft.AspNetCore.Http;
using Moq;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Files.Attachments;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Files.Attachments;

public class UploadFileTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UploadFile_ValidImage_Succeeds()
    {
        App.StorageServiceMock.Setup(s =>
               s.UploadPrivateAsync(
                   It.IsAny<string>(),
                   It.IsAny<Stream>(),
                   It.IsAny<string>(),
                   It.IsAny<CancellationToken>()))
           .ReturnsAsync("test-s3-key.png");

        var client = CreateIdempotentClient();

        var stream = new MemoryStream(new byte[1024]);
        var req = new UploadFileRequest
        {
            Purpose = FilePurpose.IdProof,
            ExpiryDate = new DateOnly(2030, 12, 31),
            File = new FormFile(stream, 0, stream.Length, "File", "test.png")
            {
                Headers = new HeaderDictionary(),
                ContentType = "image/png"
            }
        };

        var (rsp, res) =
            await client.POSTAsync<UploadFileEndpoint, UploadFileRequest, FileResponse>(req, true);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.FileType.ShouldBe(FileType.Image);
        res.Purpose.ShouldBe(FilePurpose.IdProof);
        res.ExpiryDate.ShouldBe(new DateOnly(2030, 12, 31));
        res.EmployeeId.ShouldBe(DefaultEmployeeId);
        res.UploadedById.ShouldBe(DefaultEmployeeId);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        App.StorageServiceMock.Verify(
            s => s.UploadPrivateAsync(
                It.Is<string>(key
                    => key.StartsWith(
                        $"private/organizations/{DefaultOrganizationId}/employees/{DefaultEmployeeId}/idproof/")),
                It.IsAny<Stream>(),
                "image/png",
                It.IsAny<CancellationToken>()),
            Times.Once);
        App.StorageServiceMock.Verify(
            s => s.UploadPublicAsync(
                It.IsAny<string>(),
                It.IsAny<Stream>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task UploadFile_UnsupportedType_ReturnsBadRequest()
    {
        var client = CreateIdempotentClient();

        var stream = new MemoryStream(new byte[1024]);
        var req = new UploadFileRequest
        {
            Purpose = FilePurpose.Other,
            File = new FormFile(stream, 0, stream.Length, "File", "test.exe")
            {
                Headers = new HeaderDictionary(),
                ContentType = "application/x-msdownload"
            }
        };

        var (rsp, _) = await client.POSTAsync<UploadFileEndpoint, UploadFileRequest, EmptyResponse>(req, true);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var resText = await rsp.Content.ReadAsStringAsync();
        resText.ShouldContain("Unsupported file type");
    }

    [Fact]
    public async Task UploadFile_ForOtherEmployee_WithoutPermission_ReturnsForbidden()
    {
        var targetEmpId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var targetUserId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = targetUserId, ClerkId = $"c_{targetUserId:N}", Email = $"target_{targetUserId:N}@test.com",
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
            await db.SaveChangesAsync();
            targetEmpId = targetEmp.Id;
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });

        var stream = new MemoryStream(new byte[1024]);
        var req = new UploadFileRequest
        {
            EmployeeId = targetEmpId,
            Purpose = FilePurpose.ReimbursementProof,
            File = new FormFile(stream, 0, stream.Length, "File", "receipt.jpg")
            {
                Headers = new HeaderDictionary(),
                ContentType = "image/jpeg"
            }
        };

        var (rsp, _) = await client.POSTAsync<UploadFileEndpoint, UploadFileRequest, EmptyResponse>(req, true);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task UploadFile_ForOtherEmployee_WithGlobalPermission_Succeeds()
    {
        var targetEmpId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var targetUserId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = targetUserId, ClerkId = $"c_{targetUserId:N}", Email = $"t2_{targetUserId:N}@test.com",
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
            await db.SaveChangesAsync();
            targetEmpId = targetEmp.Id;
        });

        App.StorageServiceMock.Setup(s =>
               s.UploadPrivateAsync(
                   It.IsAny<string>(),
                   It.IsAny<Stream>(),
                   It.IsAny<string>(),
                   It.IsAny<CancellationToken>()))
           .ReturnsAsync("test-s3-contract.pdf");

        var client = CreateIdempotentClient();

        var stream = new MemoryStream(new byte[1024]);
        var req = new UploadFileRequest
        {
            EmployeeId = targetEmpId,
            Purpose = FilePurpose.Contract,
            File = new FormFile(stream, 0, stream.Length, "File", "contract.pdf")
            {
                Headers = new HeaderDictionary(),
                ContentType = "application/pdf"
            }
        };

        var (rsp, res) = await client.POSTAsync<UploadFileEndpoint, UploadFileRequest, FileResponse>(req, true);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        res.ShouldNotBeNull();
        res.EmployeeId.ShouldBe(targetEmpId);
        res.UploadedById.ShouldBe(DefaultEmployeeId);
    }
}