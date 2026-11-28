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

public class UpdateOrganizationImageTests(SeyalAppFixture app) : SeyalTestBase(app)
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
    public async Task UpdateOrganizationImage_InitialUpload_Succeeds()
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

        var request = new UploadImageRequest
        {
            Id = DefaultOrganizationId,
            File = CreateDummyFile("logo.jpg", "image/jpeg")
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.PUTAsync<UpdateOrganizationImageEndpoint, UploadImageRequest, ProfileImageResponse>(
                request,
                true);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Url.ShouldContain($"public/organizations/{DefaultOrganizationId}/");
        res.Url.ShouldEndWith(".jpg");

        var profileImage = await ExecuteDbContextAsync(async db =>
                               await db.ProfileImages.AsNoTracking()
                                       .FirstOrDefaultAsync(p
                                           => p.OrganizationId == DefaultOrganizationId &&
                                              p.Type == ImageType.Organization));
        profileImage.ShouldNotBeNull();
        profileImage.ObjectKey.ShouldStartWith($"public/organizations/{DefaultOrganizationId}/");

        App.StorageServiceMock.Verify(
            s => s.UploadPublicAsync(
                It.Is<string>(k => k.StartsWith($"public/organizations/{DefaultOrganizationId}/")),
                It.IsAny<Stream>(),
                "image/jpeg",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task UpdateOrganizationImage_UpdateExisting_CallsDeleteAndUpload()
    {
        App.StorageServiceMock.Reset();
        App.StorageServiceMock.Setup(s => s.DeletePublicAsync(
               "public/organizations/old-logo.jpg",
               It.IsAny<CancellationToken>()))
           .Returns(Task.CompletedTask).Verifiable();
        App.StorageServiceMock
           .Setup(s => s.UploadPublicAsync(
               It.IsAny<string>(),
               It.IsAny<Stream>(),
               It.IsAny<string>(),
               It.IsAny<CancellationToken>()))
           .ReturnsAsync((string key, Stream _, string _, CancellationToken _) => key).Verifiable();

        await ExecuteDbContextAsync(async db =>
        {
            var existingImage = new ProfileImage
            {
                OrganizationId = DefaultOrganizationId,
                Type = ImageType.Organization,
                ObjectKey = "public/organizations/old-logo.jpg"
            };
            db.ProfileImages.Add(existingImage);
            await db.SaveChangesAsync();
        });

        var request = new UploadImageRequest
        {
            Id = DefaultOrganizationId,
            File = CreateDummyFile("new-logo.png", "image/png")
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.PUTAsync<UpdateOrganizationImageEndpoint, UploadImageRequest, ProfileImageResponse>(
                request,
                true);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Url.ShouldContain($"public/organizations/{DefaultOrganizationId}/");
        res.Url.ShouldEndWith(".png");

        App.StorageServiceMock.Verify(
            s => s.DeletePublicAsync("public/organizations/old-logo.jpg", It.IsAny<CancellationToken>()),
            Times.Once);
        App.StorageServiceMock.Verify(
            s => s.UploadPublicAsync(
                It.Is<string>(k => k.StartsWith($"public/organizations/{DefaultOrganizationId}/")),
                It.IsAny<Stream>(),
                "image/png",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task UpdateOrganizationImage_ForeignOrganization_ReturnsForbidden()
    {
        var otherOrganizationId = Guid.NewGuid();

        var request = new UploadImageRequest
        {
            Id = otherOrganizationId,
            File = CreateDummyFile("hacker.jpg", "image/jpeg")
        };

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.PUTAsync<UpdateOrganizationImageEndpoint, UploadImageRequest, EmptyResponse>(
                           request,
                           true);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task UpdateOrganizationImage_InvalidFileType_ReturnsBadRequest()
    {
        var request = new UploadImageRequest
        {
            Id = DefaultOrganizationId,
            File = CreateDummyFile("document.pdf", "application/pdf")
        };

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.PUTAsync<UpdateOrganizationImageEndpoint, UploadImageRequest, EmptyResponse>(
                           request,
                           true);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var responseBody = await rsp.Content.ReadAsStringAsync();
        responseBody.ShouldContain("Only JPEG, PNG, WebP, and SVG images are allowed.");
    }
}