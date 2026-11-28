using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.Addresses;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Addresses;

public class UpdateEmployeeAddressTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateEmployeeAddress_NewAddress_CreatesAndReturnsCreated()
    {
        var employeeId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var userId = Guid.NewGuid();
            var user = new User
            {
                Id = userId, ClerkId = $"c_{userId:N}", Email = $"emp_{userId:N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            var employee = new Employee
            {
                Id = Guid.NewGuid(),
                OrganizationId = DefaultOrganizationId,
                UserId = userId,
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

        var request = new UpsertAddressRequest
        {
            Id = employeeId,
            AddressLine = "100 Employee Road",
            City = "Worker City",
            State = "WA",
            Zip = "98001",
            Country = "USA",
            Lat = 47.6062,
            Long = -122.3321
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.PUTAsync<UpdateEmployeeAddressEndpoint, UpsertAddressRequest, AddressDto>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.AddressLine.ShouldBe("100 Employee Road");
        res.City.ShouldBe("Worker City");
        res.Lat.ShouldBe(47.6062);
        res.ConcurrencyToken.ShouldNotBeNullOrEmpty();

        var savedAddress = await ExecuteDbContextAsync(async db =>
                               await db.Addresses.AsNoTracking().FirstOrDefaultAsync(a => a.EmployeeId == employeeId));
        savedAddress.ShouldNotBeNull();
        savedAddress.AddressLine.ShouldBe("100 Employee Road");
    }

    [Fact]
    public async Task UpdateEmployeeAddress_ExistingAddress_UpdatesAndReturnsOk()
    {
        var employeeId = Guid.Empty;
        var addressId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var userId = Guid.NewGuid();
            var user = new User
            {
                Id = userId, ClerkId = $"c_{userId:N}", Email = $"emp_{userId:N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            var employee = new Employee
            {
                Id = Guid.NewGuid(),
                OrganizationId = DefaultOrganizationId,
                UserId = userId,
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

            var address = new Address { EmployeeId = employee.Id, AddressLine = "Old Line", City = "Old City" };
            db.Addresses.Add(address);
            await db.SaveChangesAsync();

            var freshAddress = await db.Addresses.AsNoTracking().FirstAsync(a => a.Id == address.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshAddress.xmin);
            employeeId = employee.Id;
            addressId = address.Id;
        });

        var request = new UpsertAddressRequest
        {
            Id = employeeId,
            IfMatch = ifMatch,
            AddressLine = "New Line",
            City = "New City"
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, res) =
            await client.PUTAsync<UpdateEmployeeAddressEndpoint, UpsertAddressRequest, AddressDto>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.AddressLine.ShouldBe("New Line");
        res.City.ShouldBe("New City");

        var updatedAddress = await ExecuteDbContextAsync(async db =>
                                 await db.Addresses.AsNoTracking().FirstAsync(a => a.Id == addressId));
        updatedAddress.AddressLine.ShouldBe("New Line");
    }

    [Fact]
    public async Task UpdateEmployeeAddress_ConcurrencyMismatch_ReturnsPreconditionFailed()
    {
        var employeeId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var userId = Guid.NewGuid();
            var user = new User
            {
                Id = userId, ClerkId = $"c_{userId:N}", Email = $"emp_{userId:N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            var employee = new Employee
            {
                Id = Guid.NewGuid(),
                OrganizationId = DefaultOrganizationId,
                UserId = userId,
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

            var address = new Address { EmployeeId = employee.Id, AddressLine = "Static Line", City = "Static City" };
            db.Addresses.Add(address);
            await db.SaveChangesAsync();
            employeeId = employee.Id;
        });

        var badIfMatch = ConcurrencyTokenHelper.ToHeader(999999);

        var request = new UpsertAddressRequest
        {
            Id = employeeId,
            IfMatch = badIfMatch,
            AddressLine = "Conflict Attempt"
        };

        var client = CreateIdempotentClient(badIfMatch);

        var (rsp, _) =
            await client.PUTAsync<UpdateEmployeeAddressEndpoint, UpsertAddressRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task UpdateEmployeeAddress_EmployeeNotFound_ReturnsNotFound()
    {
        var request = new UpsertAddressRequest
        {
            Id = Guid.NewGuid(),
            AddressLine = "Ghost Line"
        };

        var client = CreateIdempotentClient();

        var (rsp, _) =
            await client.PUTAsync<UpdateEmployeeAddressEndpoint, UpsertAddressRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}