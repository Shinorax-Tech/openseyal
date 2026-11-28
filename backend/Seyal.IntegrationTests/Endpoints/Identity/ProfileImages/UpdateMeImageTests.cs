using System.Net;
using FastEndpoints;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Moq;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.ProfileImages;
using Seyal.Features.Identity.ProfileImages;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Identity.ProfileImages;

public class UpdateMeImageTests(SeyalAppFixture app) : SeyalTestBase(app)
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
    public async Task UpdateMeImage_InitialUpload_Succeeds()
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

        var userId = DefaultUserId;

        var request = new UploadMeImageRequest
        {
            File = CreateDummyFile("me-avatar.jpg", "image/jpeg")
        };

        var client = CreateIdempotentClient();

        var (rsp, res) = await client.PUTAsync<UpdateMeImageEndpoint, UploadMeImageRequest, ProfileImageResponse>(
                             request,
                             true);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Url.ShouldContain($"public/users/{userId}/");
        res.Url.ShouldEndWith(".jpg");

        var profileImage = await ExecuteDbContextAsync(async db =>
                               await db.ProfileImages.AsNoTracking()
                                       .FirstOrDefaultAsync(p => p.UserId == userId && p.Type == ImageType.User));

        profileImage.ShouldNotBeNull();
        profileImage.ObjectKey.ShouldStartWith($"public/users/{userId}/");

        App.StorageServiceMock.Verify(
            s => s.UploadPublicAsync(
                It.Is<string>(k => k.StartsWith($"public/users/{userId}/")),
                It.IsAny<Stream>(),
                "image/jpeg",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task UpdateMeImage_UpdateExisting_CallsDeleteAndUpload()
    {
        App.StorageServiceMock.Reset();
        App.StorageServiceMock
           .Setup(s => s.DeletePublicAsync("public/users/old-me-avatar.png", It.IsAny<CancellationToken>()))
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

        var userId = DefaultUserId;

        await ExecuteDbContextAsync(async db =>
        {
            var existingImage = new ProfileImage
                { UserId = userId, Type = ImageType.User, ObjectKey = "public/users/old-me-avatar.png" };
            db.ProfileImages.Add(existingImage);
            await db.SaveChangesAsync();
        });

        var request = new UploadMeImageRequest
        {
            File = CreateDummyFile("new-avatar.webp", "image/webp")
        };

        var client = CreateIdempotentClient();

        var (rsp, res) = await client.PUTAsync<UpdateMeImageEndpoint, UploadMeImageRequest, ProfileImageResponse>(
                             request,
                             true);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Url.ShouldContain($"public/users/{userId}/");
        res.Url.ShouldEndWith(".webp");

        App.StorageServiceMock.Verify(
            s => s.DeletePublicAsync("public/users/old-me-avatar.png", It.IsAny<CancellationToken>()),
            Times.Once);
        App.StorageServiceMock.Verify(
            s => s.UploadPublicAsync(
                It.Is<string>(k => k.StartsWith($"public/users/{userId}/")),
                It.IsAny<Stream>(),
                "image/webp",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task UpdateMeImage_InvalidFileType_ReturnsBadRequest()
    {
        var request = new UploadMeImageRequest
        {
            File = CreateDummyFile("document.pdf", "application/pdf")
        };

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.PUTAsync<UpdateMeImageEndpoint, UploadMeImageRequest, EmptyResponse>(request, true);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var responseBody = await rsp.Content.ReadAsStringAsync();
        responseBody.ShouldContain("Only JPEG, PNG, WebP, and SVG images are allowed.");
    }
}