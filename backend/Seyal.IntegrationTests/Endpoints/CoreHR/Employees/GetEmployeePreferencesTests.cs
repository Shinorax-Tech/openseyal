using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Employees.Preferences;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Employees;

public class GetEmployeePreferencesTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private async Task<(Guid UserId, Guid EmployeeId)> CreateEmployeeAsync()
    {
        var userId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                Id = userId,
                ClerkId = $"clerk_{userId:N}",
                Email = $"emp_{userId:N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            var employee = new Employee
            {
                Id = employeeId,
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
        });

        return (userId, employeeId);
    }

    [Fact]
    public async Task GetEmployeePreferences_SelfUser_ReturnsPreferencesAndOk()
    {
        var (userId, employeeId) = await CreateEmployeeAsync();

        // Self user without special permissions
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-UserId", userId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OrganizationId", DefaultOrganizationId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", employeeId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        });

        var (rsp, res) = await client
                             .GETAsync<GetEmployeePreferencesEndpoint, GetEmployeePreferencesRequest,
                                 NotificationPreferencesResponse>(new() { Id = employeeId });

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.EmployeeId.ShouldBe(employeeId);
        res.ConcurrencyToken.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task GetEmployeePreferences_OtherUserWithPermission_ReturnsPreferencesAndOk()
    {
        var (_, employeeId) = await CreateEmployeeAsync();

        // Client with full admin permissions (including EmployeesRead)
        var client = CreateClient();

        var (rsp, res) = await client
                             .GETAsync<GetEmployeePreferencesEndpoint, GetEmployeePreferencesRequest,
                                 NotificationPreferencesResponse>(new() { Id = employeeId });

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.EmployeeId.ShouldBe(employeeId);
    }

    [Fact]
    public async Task GetEmployeePreferences_OtherUserWithoutPermission_ReturnsForbidden()
    {
        var (_, employeeId) = await CreateEmployeeAsync();

        // Call as a user without EmployeesRead permission
        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); });

        var (rsp, _) =
            await client.GETAsync<GetEmployeePreferencesEndpoint, GetEmployeePreferencesRequest, EmptyResponse>(
                new() { Id = employeeId });

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GetEmployeePreferences_NonExistingEmployee_ReturnsNotFound()
    {
        var client = CreateClient();

        var (rsp, _) =
            await client.GETAsync<GetEmployeePreferencesEndpoint, GetEmployeePreferencesRequest, EmptyResponse>(
                new() { Id = Guid.NewGuid() });

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}