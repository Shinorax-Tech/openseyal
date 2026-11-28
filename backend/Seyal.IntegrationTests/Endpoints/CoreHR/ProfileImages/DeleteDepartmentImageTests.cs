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

public class DeleteDepartmentImageTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeleteDepartmentImage_ExistingImage_Succeeds()
    {
        App.StorageServiceMock.Reset();
        App.StorageServiceMock
           .Setup(s => s.DeletePublicAsync(
               "public/departments/dept-image-to-delete.jpg",
               It.IsAny<CancellationToken>()))
           .Returns(Task.CompletedTask)
           .Verifiable();

        var departmentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var department = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "HR" };
            db.Departments.Add(department);

            var profileImage = new ProfileImage
            {
                DepartmentId = department.Id,
                Type = ImageType.Department,
                ObjectKey = "public/departments/dept-image-to-delete.jpg"
            };
            db.ProfileImages.Add(profileImage);
            await db.SaveChangesAsync();
            departmentId = department.Id;
        });

        var request = new DeleteImageRequest { Id = departmentId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<Department>(departmentId));

        var (rsp, _) =
            await client.DELETEAsync<DeleteDepartmentImageEndpoint, DeleteImageRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var deletedImage = await ExecuteDbContextAsync(async db =>
                               await db.ProfileImages.AsNoTracking()
                                       .FirstOrDefaultAsync(p
                                           => p.DepartmentId == departmentId && p.Type == ImageType.Department));
        deletedImage.ShouldBeNull();

        App.StorageServiceMock.Verify(
            s => s.DeletePublicAsync("public/departments/dept-image-to-delete.jpg", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task DeleteDepartmentImage_NoImage_ReturnsNotFound()
    {
        var departmentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var department = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Finance" };
            db.Departments.Add(department);
            await db.SaveChangesAsync();
            departmentId = department.Id;
        });

        var request = new DeleteImageRequest { Id = departmentId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<Department>(departmentId));

        var (rsp, _) =
            await client.DELETEAsync<DeleteDepartmentImageEndpoint, DeleteImageRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeleteDepartmentImage_ForeignDepartment_ReturnsNotFound()
    {
        var foreignDepartmentId = Guid.NewGuid();

        var request = new DeleteImageRequest { Id = foreignDepartmentId };
        var client = CreateIdempotentClient("0");

        var (rsp, _) =
            await client.DELETEAsync<DeleteDepartmentImageEndpoint, DeleteImageRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}