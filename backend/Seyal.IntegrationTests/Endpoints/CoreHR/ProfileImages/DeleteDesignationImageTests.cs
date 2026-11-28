using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Moq;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.ProfileImages;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.ProfileImages;

public class DeleteDesignationImageTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeleteDesignationImage_ExistingImage_Succeeds()
    {
        App.StorageServiceMock.Reset();
        App.StorageServiceMock
           .Setup(s => s.DeletePublicAsync(
               "public/designations/desig-image-to-delete.jpg",
               It.IsAny<CancellationToken>()))
           .Returns(Task.CompletedTask)
           .Verifiable();

        var designationId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "QA Dept" };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var designation = new Designation
                { OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = "QA Engineer" };
            db.Designations.Add(designation);

            var profileImage = new ProfileImage
            {
                DesignationId = designation.Id,
                Type = ImageType.Designation,
                ObjectKey = "public/designations/desig-image-to-delete.jpg"
            };
            db.ProfileImages.Add(profileImage);
            await db.SaveChangesAsync();
            designationId = designation.Id;
            token = ConcurrencyTokenHelper.ToHeader(profileImage.xmin);
        });

        var request = new DeleteImageRequest { Id = designationId, IfMatch = token };
        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client.DELETEAsync<DeleteDesignationImageEndpoint, DeleteImageRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var deletedImage = await ExecuteDbContextAsync(async db =>
                               await db.ProfileImages.AsNoTracking()
                                       .FirstOrDefaultAsync(p
                                           => p.DesignationId == designationId && p.Type == ImageType.Designation));
        deletedImage.ShouldBeNull();

        App.StorageServiceMock.Verify(
            s => s.DeletePublicAsync("public/designations/desig-image-to-delete.jpg", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task DeleteDesignationImage_NoImage_ReturnsNotFound()
    {
        var designationId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept =
                new Department
                    { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "DevOps Dept" };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var designation = new Designation
                { OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = "DevOps" };
            db.Designations.Add(designation);
            await db.SaveChangesAsync();
            designationId = designation.Id;
        });

        var request = new DeleteImageRequest { Id = designationId, IfMatch = "\"1\"" };
        var client = CreateIdempotentClient("1");

        var (rsp, _) =
            await client.DELETEAsync<DeleteDesignationImageEndpoint, DeleteImageRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeleteDesignationImage_ForeignDesignation_ReturnsNotFound()
    {
        var foreignDesignationId = Guid.NewGuid();

        var request = new DeleteImageRequest { Id = foreignDesignationId, IfMatch = "\"1\"" };
        var client = CreateIdempotentClient("1");

        var (rsp, _) =
            await client.DELETEAsync<DeleteDesignationImageEndpoint, DeleteImageRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}