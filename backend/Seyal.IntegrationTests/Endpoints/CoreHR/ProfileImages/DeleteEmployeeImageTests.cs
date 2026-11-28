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

public class DeleteEmployeeImageTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeleteEmployeeImage_ExistingImage_Succeeds()
    {
        App.StorageServiceMock.Reset();
        App.StorageServiceMock
           .Setup(s => s.DeletePublicAsync("public/employees/emp-avatar-to-delete.jpg", It.IsAny<CancellationToken>()))
           .Returns(Task.CompletedTask)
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

            var profileImage = new ProfileImage
            {
                EmployeeId = employee.Id,
                Type = ImageType.Employee,
                ObjectKey = "public/employees/emp-avatar-to-delete.jpg"
            };
            db.ProfileImages.Add(profileImage);
            await db.SaveChangesAsync();
            employeeId = employee.Id;
        });

        var request = new DeleteImageRequest { Id = employeeId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<Employee>(employeeId));

        var (rsp, _) =
            await client.DELETEAsync<DeleteEmployeeImageEndpoint, DeleteImageRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var deletedImage = await ExecuteDbContextAsync(async db =>
                               await db.ProfileImages.AsNoTracking()
                                       .FirstOrDefaultAsync(p
                                           => p.EmployeeId == employeeId && p.Type == ImageType.Employee));
        deletedImage.ShouldBeNull();

        App.StorageServiceMock.Verify(
            s => s.DeletePublicAsync("public/employees/emp-avatar-to-delete.jpg", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task DeleteEmployeeImage_NoImage_ReturnsNotFound()
    {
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

        var request = new DeleteImageRequest { Id = employeeId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<Employee>(employeeId));

        var (rsp, _) =
            await client.DELETEAsync<DeleteEmployeeImageEndpoint, DeleteImageRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeleteEmployeeImage_ForeignEmployee_ReturnsNotFound()
    {
        var foreignEmployeeId = Guid.NewGuid();

        var request = new DeleteImageRequest { Id = foreignEmployeeId };
        var client = CreateIdempotentClient("0");

        var (rsp, _) =
            await client.DELETEAsync<DeleteEmployeeImageEndpoint, DeleteImageRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}