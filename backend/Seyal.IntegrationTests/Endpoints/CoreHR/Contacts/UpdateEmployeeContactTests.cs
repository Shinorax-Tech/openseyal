using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.Contacts;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Contacts;

public class UpdateEmployeeContactTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateEmployeeContact_OwnEmployee_CreatesAndUpdatesContact()
    {
        var employeeId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var userId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = userId, ClerkId = $"c_{userId:N}", Email = $"emp_{userId:N}@test.com",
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

        var request = new UpsertContactRequest
        {
            Id = employeeId,
            Phone = "555-123-4567",
            AlternatePhone = "555-987-6543",
            Email = "emp.contact@test.com"
        };

        var client = CreateIdempotentClient();

        // Create (PUT when null -> returns 201 Created)
        var (rspCreate, resCreate) =
            await client.PUTAsync<UpdateEmployeeContactEndpoint, UpsertContactRequest, ContactDto>(request);

        rspCreate.StatusCode.ShouldBe(HttpStatusCode.Created);
        resCreate.ShouldNotBeNull();
        resCreate.Phone.ShouldBe("555-123-4567");
        resCreate.Email.ShouldBe("emp.contact@test.com");
        resCreate.ConcurrencyToken.ShouldNotBeNullOrEmpty();

        // Verify DB
        var dbContactCreate = await ExecuteDbContextAsync(async db =>
                                  await db.Contacts.AsNoTracking()
                                          .FirstOrDefaultAsync(c => c.EmployeeId == employeeId));
        dbContactCreate.ShouldNotBeNull();
        dbContactCreate.Phone.ShouldBe("555-123-4567");

        // Update (PUT when exists -> returns 200 OK with If-Match)
        var updateRequest = new UpsertContactRequest
        {
            Id = employeeId,
            IfMatch = resCreate.ConcurrencyToken,
            Phone = "111-222-3333",
            Email = "emp.updated@test.com"
        };

        var updateClient = CreateIdempotentClient(resCreate.ConcurrencyToken);

        var (rspUpdate, resUpdate) =
            await updateClient.PUTAsync<UpdateEmployeeContactEndpoint, UpsertContactRequest, ContactDto>(updateRequest);

        rspUpdate.StatusCode.ShouldBe(HttpStatusCode.OK);
        resUpdate.Phone.ShouldBe("111-222-3333");
        resUpdate.Email.ShouldBe("emp.updated@test.com");

        var dbContactUpdate = await ExecuteDbContextAsync(async db =>
                                  await db.Contacts.AsNoTracking()
                                          .FirstOrDefaultAsync(c => c.EmployeeId == employeeId));
        dbContactUpdate.ShouldNotBeNull();
        dbContactUpdate.Phone.ShouldBe("111-222-3333");
    }

    [Fact]
    public async Task UpdateEmployeeContact_MissingIfMatchForUpdate_ReturnsBadRequest()
    {
        var employeeId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var userId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = userId, ClerkId = $"c_{userId:N}", Email = $"emp_{userId:N}@test.com",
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

            var contact = new Contact
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id, UserId = userId, Phone = "Old",
                Email = "old@test.com"
            };
            db.Contacts.Add(contact);
            await db.SaveChangesAsync();
            employeeId = employee.Id;
        });

        var request = new UpsertContactRequest
        {
            Id = employeeId,
            Phone = "New",
            Email = "new@test.com"
        };

        var client = CreateIdempotentClient();

        var (rsp, _) =
            await client.PUTAsync<UpdateEmployeeContactEndpoint, UpsertContactRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Invalid or missing If-Match header.");
    }

    [Fact]
    public async Task UpdateEmployeeContact_InvalidIfMatch_ReturnsPreconditionFailed()
    {
        var employeeId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var userId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = userId, ClerkId = $"c_{userId:N}", Email = $"emp_{userId:N}@test.com",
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

            var contact = new Contact
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id, UserId = userId, Phone = "Old",
                Email = "old@test.com"
            };
            db.Contacts.Add(contact);
            await db.SaveChangesAsync();
            employeeId = employee.Id;
        });

        var invalidIfMatch = ConcurrencyTokenHelper.ToHeader(999999);

        var request = new UpsertContactRequest
        {
            Id = employeeId,
            Phone = "New",
            Email = "new@test.com"
        };

        var client = CreateIdempotentClient(invalidIfMatch);

        var (rsp, _) =
            await client.PUTAsync<UpdateEmployeeContactEndpoint, UpsertContactRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }
}