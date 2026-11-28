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

public class UpdateDesignationImageTests(SeyalAppFixture app) : SeyalTestBase(app)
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
    public async Task UpdateDesignationImage_InitialUpload_Succeeds()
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

        var designationId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Dev Dept" };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var designation = new Designation
                { OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = "Software Engineer" };
            db.Designations.Add(designation);
            await db.SaveChangesAsync();
            designationId = designation.Id;
        });

        var request = new UploadImageRequest
        {
            Id = designationId,
            File = CreateDummyFile("desig.jpg", "image/jpeg")
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.PUTAsync<UpdateDesignationImageEndpoint, UploadImageRequest, ProfileImageResponse>(
                request,
                true);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Url.ShouldContain($"public/designations/{designationId}/");
        res.Url.ShouldEndWith(".jpg");

        var profileImage = await ExecuteDbContextAsync(async db =>
                               await db.ProfileImages.AsNoTracking()
                                       .FirstOrDefaultAsync(p
                                           => p.DesignationId == designationId && p.Type == ImageType.Designation));
        profileImage.ShouldNotBeNull();
        profileImage.ObjectKey.ShouldStartWith($"public/designations/{designationId}/");

        App.StorageServiceMock.Verify(
            s => s.UploadPublicAsync(
                It.Is<string>(k => k.StartsWith($"public/designations/{designationId}/")),
                It.IsAny<Stream>(),
                "image/jpeg",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task UpdateDesignationImage_UpdateExisting_CallsDeleteAndUpload()
    {
        App.StorageServiceMock.Reset();
        App.StorageServiceMock
           .Setup(s => s.DeletePublicAsync("public/designations/old-desig.png", It.IsAny<CancellationToken>()))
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

        var designationId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "PM Dept" };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var designation = new Designation
                { OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = "Product Manager" };
            db.Designations.Add(designation);

            var existingImage = new ProfileImage
            {
                DesignationId = designation.Id,
                Type = ImageType.Designation,
                ObjectKey = "public/designations/old-desig.png"
            };
            db.ProfileImages.Add(existingImage);
            await db.SaveChangesAsync();
            designationId = designation.Id;
        });

        var request = new UploadImageRequest
        {
            Id = designationId,
            File = CreateDummyFile("new-desig.webp", "image/webp")
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.PUTAsync<UpdateDesignationImageEndpoint, UploadImageRequest, ProfileImageResponse>(
                request,
                true);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Url.ShouldContain($"public/designations/{designationId}/");
        res.Url.ShouldEndWith(".webp");

        App.StorageServiceMock.Verify(
            s => s.DeletePublicAsync("public/designations/old-desig.png", It.IsAny<CancellationToken>()),
            Times.Once);
        App.StorageServiceMock.Verify(
            s => s.UploadPublicAsync(
                It.Is<string>(k => k.StartsWith($"public/designations/{designationId}/")),
                It.IsAny<Stream>(),
                "image/webp",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task UpdateDesignationImage_ForeignDesignation_ReturnsNotFound()
    {
        var foreignDesignationId = Guid.NewGuid();

        var request = new UploadImageRequest
        {
            Id = foreignDesignationId,
            File = CreateDummyFile("hacker.jpg", "image/jpeg")
        };

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.PUTAsync<UpdateDesignationImageEndpoint, UploadImageRequest, EmptyResponse>(
                           request,
                           true);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}