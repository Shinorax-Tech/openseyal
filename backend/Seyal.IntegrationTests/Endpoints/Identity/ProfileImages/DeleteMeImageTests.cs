using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Moq;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Identity.ProfileImages;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Identity.ProfileImages;

public class DeleteMeImageTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeleteMeImage_ExistingImage_Succeeds()
    {
        App.StorageServiceMock.Reset();
        App.StorageServiceMock
           .Setup(s => s.DeletePublicAsync("public/users/me-avatar-to-delete.jpg", It.IsAny<CancellationToken>()))
           .Returns(Task.CompletedTask)
           .Verifiable();

        var userId = DefaultUserId;

        await ExecuteDbContextAsync(async db =>
        {
            var profileImage = new ProfileImage
                { UserId = userId, Type = ImageType.User, ObjectKey = "public/users/me-avatar-to-delete.jpg" };
            db.ProfileImages.Add(profileImage);
            await db.SaveChangesAsync();
        });

        var imageToken = await ExecuteDbContextAsync(async db =>
                             (await db.ProfileImages.AsNoTracking().FirstAsync(p => p.UserId == userId)).xmin
                             .ToString());
        var client = CreateIdempotentClient(imageToken);

        var (rsp, _) = await client.DELETEAsync<DeleteMeImageEndpoint, EmptyResponse>();

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var deletedImage = await ExecuteDbContextAsync(async db =>
                               await db.ProfileImages.AsNoTracking()
                                       .FirstOrDefaultAsync(p => p.UserId == userId && p.Type == ImageType.User));
        deletedImage.ShouldBeNull();

        App.StorageServiceMock.Verify(
            s => s.DeletePublicAsync("public/users/me-avatar-to-delete.jpg", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task DeleteMeImage_NoImage_ReturnsNotFound()
    {
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<Employee>(DefaultEmployeeId));

        var (rsp, _) = await client.DELETEAsync<DeleteMeImageEndpoint, EmptyResponse>();

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}