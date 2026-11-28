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

public class UpdateEmployeeImageTests(SeyalAppFixture app) : SeyalTestBase(app)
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
    public async Task UpdateEmployeeImage_InitialUpload_Succeeds()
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

        var employeeId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var userId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = userId,
                    ClerkId = $"c_{userId:N}",
                    Email = $"emp_{userId:N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });
            var employee = new Employee
            {
                UserId = userId,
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
            db.Employees.Add(employee);
            await db.SaveChangesAsync();
            employeeId = employee.Id;
        });

        var request = new UploadImageRequest
        {
            Id = employeeId,
            File = CreateDummyFile("avatar.jpg", "image/jpeg")
        };

        var client = CreateIdempotentClient();

        var (rsp, res) = await client.PUTAsync<UpdateEmployeeImageEndpoint, UploadImageRequest, ProfileImageResponse>(
                             request,
                             true);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Url.ShouldContain($"public/employees/{employeeId}/");
        res.Url.ShouldEndWith(".jpg");
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag.ShouldNotBeNull();

        var profileImage = await ExecuteDbContextAsync(async db =>
                               await db.ProfileImages.AsNoTracking()
                                       .FirstOrDefaultAsync(p
                                           => p.EmployeeId == employeeId && p.Type == ImageType.Employee));
        profileImage.ShouldNotBeNull();
        profileImage.ObjectKey.ShouldStartWith($"public/employees/{employeeId}/");
    }

    [Fact]
    public async Task UpdateEmployeeImage_UpdateExisting_CallsDeleteAndUpload()
    {
        App.StorageServiceMock.Reset();
        App.StorageServiceMock
           .Setup(s => s.DeletePublicAsync("public/employees/old-avatar.png", It.IsAny<CancellationToken>()))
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

        var employeeId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var userId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = userId,
                    ClerkId = $"c_{userId:N}",
                    Email = $"emp_{userId:N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });
            var employee = new Employee
            {
                UserId = userId,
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
            db.Employees.Add(employee);

            var existingImage = new ProfileImage
            {
                EmployeeId = employee.Id,
                Type = ImageType.Employee,
                ObjectKey = "public/employees/old-avatar.png"
            };
            db.ProfileImages.Add(existingImage);
            await db.SaveChangesAsync();
            employeeId = employee.Id;
        });

        var request = new UploadImageRequest
        {
            Id = employeeId,
            File = CreateDummyFile("new-avatar.webp", "image/webp")
        };

        var client = CreateIdempotentClient();

        var (rsp, res) = await client.PUTAsync<UpdateEmployeeImageEndpoint, UploadImageRequest, ProfileImageResponse>(
                             request,
                             true);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Url.ShouldContain($"public/employees/{employeeId}/");
        res.Url.ShouldEndWith(".webp");
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag.ShouldNotBeNull();

        App.StorageServiceMock.Verify(
            s => s.DeletePublicAsync("public/employees/old-avatar.png", It.IsAny<CancellationToken>()),
            Times.Once);
        App.StorageServiceMock.Verify(
            s => s.UploadPublicAsync(
                It.Is<string>(k => k.StartsWith($"public/employees/{employeeId}/")),
                It.IsAny<Stream>(),
                "image/webp",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task UpdateEmployeeImage_ForeignEmployee_ReturnsNotFound()
    {
        var foreignEmployeeId = Guid.NewGuid();

        var request = new UploadImageRequest
        {
            Id = foreignEmployeeId,
            File = CreateDummyFile("hacker.jpg", "image/jpeg")
        };

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.PUTAsync<UpdateEmployeeImageEndpoint, UploadImageRequest, EmptyResponse>(
                           request,
                           true);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}