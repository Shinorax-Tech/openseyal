using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Moq;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.ProfileImages;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.ProfileImages;

public class DeleteOrganizationImageTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeleteOrganizationImage_ExistingImage_Succeeds()
    {
        App.StorageServiceMock.Reset();
        App.StorageServiceMock
           .Setup(s => s.DeletePublicAsync(
               "public/organizations/organization-logo-to-delete.jpg",
               It.IsAny<CancellationToken>()))
           .Returns(Task.CompletedTask)
           .Verifiable();

        await ExecuteDbContextAsync(async db =>
        {
            var profileImage = new ProfileImage
            {
                OrganizationId = DefaultOrganizationId,
                Type = ImageType.Organization,
                ObjectKey = "public/organizations/organization-logo-to-delete.jpg"
            };
            db.ProfileImages.Add(profileImage);
            await db.SaveChangesAsync();
        });

        var request = new DeleteImageRequest { Id = DefaultOrganizationId };
        var imageToken = await ExecuteDbContextAsync(async db =>
                             (await db.ProfileImages.AsNoTracking()
                                      .FirstAsync(p => p.OrganizationId == DefaultOrganizationId))
                             .xmin.ToString());
        var client = CreateIdempotentClient(imageToken);

        var (rsp, _) =
            await client.DELETEAsync<DeleteOrganizationImageEndpoint, DeleteImageRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var deletedImage = await ExecuteDbContextAsync(async db =>
                               await db.ProfileImages.AsNoTracking()
                                       .FirstOrDefaultAsync(p
                                           => p.OrganizationId == DefaultOrganizationId &&
                                              p.Type == ImageType.Organization));
        deletedImage.ShouldBeNull();

        App.StorageServiceMock.Verify(
            s => s.DeletePublicAsync(
                "public/organizations/organization-logo-to-delete.jpg",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task DeleteOrganizationImage_NoImage_ReturnsNotFound()
    {
        var request = new DeleteImageRequest { Id = DefaultOrganizationId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<Organization>(DefaultOrganizationId));

        var (rsp, _) =
            await client.DELETEAsync<DeleteOrganizationImageEndpoint, DeleteImageRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeleteOrganizationImage_ForeignOrganization_ReturnsForbidden()
    {
        var foreignOrganizationId = Guid.NewGuid();

        var request = new DeleteImageRequest { Id = foreignOrganizationId };
        var client = CreateIdempotentClient("0");

        var (rsp, _) =
            await client.DELETEAsync<DeleteOrganizationImageEndpoint, DeleteImageRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}