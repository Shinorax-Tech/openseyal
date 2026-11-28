using System.Net;
using FastEndpoints;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Moq;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.ProfileImages;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.ProfileImages;

public class UpdateDepartmentImageTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private IFormFile CreateDummyFile(string fileName, string contentType)
    {
        var stream = new MemoryStream([0x00, 0x01, 0x02]);

        return new FormFile(stream, 0, stream.Length, "File", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType
        };
    }

    [Fact]
    public async Task UpdateDepartmentImage_InitialUpload_Succeeds()
    {
        App.StorageServiceMock.Reset();
        App.StorageServiceMock
           .Setup(s => s.UploadPublicAsync(
               It.IsAny<string>(),
               It.IsAny<Stream>(),
               It.IsAny<string>(),
               It.IsAny<CancellationToken>()))
           .ReturnsAsync((string key, Stream _, string _, CancellationToken _) => key)
           .Verifiable();

        var organizationId = DefaultOrganizationId;
        var departmentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var department = new Department
                { OrganizationId = organizationId, BranchId = DefaultBranchId, Name = "Engineering" };
            db.Departments.Add(department);
            await db.SaveChangesAsync();
            departmentId = department.Id;
        });

        var request = new UploadImageRequest
        {
            Id = departmentId,
            File = CreateDummyFile("dept.jpg", "image/jpeg")
        };

        var client = CreateIdempotentClient();

        var (rsp, res) = await client.PUTAsync<UpdateDepartmentImageEndpoint, UploadImageRequest, ProfileImageResponse>(
                             request,
                             true);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Url.ShouldContain($"public/departments/{departmentId}/");
        res.Url.ShouldEndWith(".jpg");

        var profileImage = await ExecuteDbContextAsync(async db =>
                               await db.ProfileImages.AsNoTracking()
                                       .FirstOrDefaultAsync(p
                                           => p.DepartmentId == departmentId && p.Type == ImageType.Department));
        profileImage.ShouldNotBeNull();
        profileImage.ObjectKey.ShouldStartWith($"public/departments/{departmentId}/");

        App.StorageServiceMock.Verify(
            s => s.UploadPublicAsync(
                It.Is<string>(k => k.StartsWith($"public/departments/{departmentId}/")),
                It.IsAny<Stream>(),
                "image/jpeg",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task UpdateDepartmentImage_UpdateExisting_CallsDeleteAndUpload()
    {
        App.StorageServiceMock.Reset();
        App.StorageServiceMock
           .Setup(s => s.DeletePublicAsync("public/departments/old-dept.png", It.IsAny<CancellationToken>()))
           .Returns(Task.CompletedTask)
           .Verifiable();
        App.StorageServiceMock
           .Setup(s => s.UploadPublicAsync(
               It.IsAny<string>(),
               It.IsAny<Stream>(),
               It.IsAny<string>(),
               It.IsAny<CancellationToken>()))
           .ReturnsAsync((string key, Stream _, string _, CancellationToken _) => key)
           .Verifiable();

        var organizationId = DefaultOrganizationId;
        var departmentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var department = new Department
                { OrganizationId = organizationId, BranchId = DefaultBranchId, Name = "Marketing" };
            db.Departments.Add(department);

            var existingImage = new ProfileImage
            {
                DepartmentId = department.Id, Type = ImageType.Department, ObjectKey = "public/departments/old-dept.png"
            };
            db.ProfileImages.Add(existingImage);
            await db.SaveChangesAsync();
            departmentId = department.Id;
        });

        var request = new UploadImageRequest
        {
            Id = departmentId,
            File = CreateDummyFile("new-dept.webp", "image/webp")
        };

        var client = CreateIdempotentClient();

        var (rsp, res) = await client.PUTAsync<UpdateDepartmentImageEndpoint, UploadImageRequest, ProfileImageResponse>(
                             request,
                             true);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Url.ShouldContain($"public/departments/{departmentId}/");
        res.Url.ShouldEndWith(".webp");

        App.StorageServiceMock.Verify(
            s => s.DeletePublicAsync("public/departments/old-dept.png", It.IsAny<CancellationToken>()),
            Times.Once);
        App.StorageServiceMock.Verify(
            s => s.UploadPublicAsync(
                It.Is<string>(k => k.StartsWith($"public/departments/{departmentId}/")),
                It.IsAny<Stream>(),
                "image/webp",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task UpdateDepartmentImage_ForeignDepartment_ReturnsNotFound()
    {
        var foreignDepartmentId = Guid.NewGuid();

        var request = new UploadImageRequest
        {
            Id = foreignDepartmentId,
            File = CreateDummyFile("hacker.jpg", "image/jpeg")
        };

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.PUTAsync<UpdateDepartmentImageEndpoint, UploadImageRequest, EmptyResponse>(
                           request,
                           true);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task UpdateDepartmentImage_InvalidFileType_ReturnsBadRequest()
    {
        var organizationId = DefaultOrganizationId;
        var departmentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var department = new Department
                { OrganizationId = organizationId, BranchId = DefaultBranchId, Name = "Sales" };
            db.Departments.Add(department);
            await db.SaveChangesAsync();
            departmentId = department.Id;
        });

        var request = new UploadImageRequest
        {
            Id = departmentId,
            File = CreateDummyFile("document.pdf", "application/pdf")
        };

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.PUTAsync<UpdateDepartmentImageEndpoint, UploadImageRequest, EmptyResponse>(
                           request,
                           true);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var responseBody = await rsp.Content.ReadAsStringAsync();
        responseBody.ShouldContain("Only JPEG, PNG, WebP, and SVG images are allowed.");
    }
}