using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Employees.Preferences;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Employees;

public class UpdateEmployeePreferencesTests(SeyalAppFixture app) : SeyalTestBase(app)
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
    public async Task UpdateEmployeePreferences_SelfUser_UpdatesAndReturnsOk()
    {
        var (userId, employeeId) = await CreateEmployeeAsync();

        var client = CreateClient();
        var (_, initialRes) = await client
                                  .GETAsync<GetEmployeePreferencesEndpoint, GetEmployeePreferencesRequest,
                                      NotificationPreferencesResponse>(new() { Id = employeeId });

        var formattedIfMatch = $"\"{initialRes.ConcurrencyToken}\"";

        var updateReq = new UpdateEmployeePreferencesRequest
        {
            Id = employeeId,
            IfMatch = formattedIfMatch,
            Preferences = new()
            {
                { "EmployeeInvited", new() { Email = false, PushApi = true, Sms = true, WhatsApp = false } },
                { "LeaveRequested", new() { Email = true, PushApi = false, Sms = false, WhatsApp = true } }
            }
        };

        // Self client setup
        var selfClient = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-UserId", userId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OrganizationId", DefaultOrganizationId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", employeeId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
            c.DefaultRequestHeaders.TryAddWithoutValidation("If-Match", formattedIfMatch);
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });

        var (rsp, res) =
            await selfClient
                .PATCHAsync<UpdateEmployeePreferencesEndpoint, UpdateEmployeePreferencesRequest,
                    NotificationPreferencesResponse>(updateReq);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();

        // Verify update persisted
        var (_, finalRes) = await client
                                .GETAsync<GetEmployeePreferencesEndpoint, GetEmployeePreferencesRequest,
                                    NotificationPreferencesResponse>(new() { Id = employeeId });

        finalRes.Preferences.ShouldContainKey("EmployeeInvited");
        finalRes.Preferences["EmployeeInvited"].Email.ShouldBeFalse();
        finalRes.Preferences["EmployeeInvited"].PushApi.ShouldBeTrue();
        finalRes.Preferences["EmployeeInvited"].Sms.ShouldBeTrue();
        finalRes.Preferences["EmployeeInvited"].WhatsApp.ShouldBeFalse();
    }

    [Fact]
    public async Task UpdateEmployeePreferences_OtherUserWithPermission_UpdatesAndReturnsOk()
    {
        var (_, employeeId) = await CreateEmployeeAsync();

        var client = CreateClient();
        var (_, initialRes) = await client
                                  .GETAsync<GetEmployeePreferencesEndpoint, GetEmployeePreferencesRequest,
                                      NotificationPreferencesResponse>(new() { Id = employeeId });

        var formattedIfMatch = $"\"{initialRes.ConcurrencyToken}\"";

        var updateReq = new UpdateEmployeePreferencesRequest
        {
            Id = employeeId,
            IfMatch = formattedIfMatch,
            Preferences = new()
            {
                { "EmployeeInvited", new() { Email = true, PushApi = true } }
            }
        };

        var adminClient = CreateIdempotentClient(formattedIfMatch);
        var (rsp, res) =
            await adminClient
                .PATCHAsync<UpdateEmployeePreferencesEndpoint, UpdateEmployeePreferencesRequest,
                    NotificationPreferencesResponse>(updateReq);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task UpdateEmployeePreferences_OtherUserWithoutPermission_ReturnsForbidden()
    {
        var (_, employeeId) = await CreateEmployeeAsync();

        var client = CreateClient();
        var (_, initialRes) = await client
                                  .GETAsync<GetEmployeePreferencesEndpoint, GetEmployeePreferencesRequest,
                                      NotificationPreferencesResponse>(new() { Id = employeeId });

        var formattedIfMatch = $"\"{initialRes.ConcurrencyToken}\"";

        var updateReq = new UpdateEmployeePreferencesRequest
        {
            Id = employeeId,
            IfMatch = formattedIfMatch,
            Preferences = new()
            {
                { "EmployeeInvited", new() { Email = true, PushApi = true } }
            }
        };

        var normalClient = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
            c.DefaultRequestHeaders.TryAddWithoutValidation("If-Match", formattedIfMatch);
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });

        var (rsp, _) =
            await normalClient
                .PATCHAsync<UpdateEmployeePreferencesEndpoint, UpdateEmployeePreferencesRequest, EmptyResponse>(
                    updateReq);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task UpdateEmployeePreferences_InvalidEventKeys_ReturnsBadRequest()
    {
        var (_, employeeId) = await CreateEmployeeAsync();

        var client = CreateClient();
        var (_, initialRes) = await client
                                  .GETAsync<GetEmployeePreferencesEndpoint, GetEmployeePreferencesRequest,
                                      NotificationPreferencesResponse>(new() { Id = employeeId });

        var formattedIfMatch = $"\"{initialRes.ConcurrencyToken}\"";

        var updateReq = new UpdateEmployeePreferencesRequest
        {
            Id = employeeId,
            IfMatch = formattedIfMatch,
            Preferences = new()
            {
                { "InvalidEventTypeKey", new() { Email = true, PushApi = true } }
            }
        };

        var adminClient = CreateIdempotentClient(formattedIfMatch);
        var (rsp, _) =
            await adminClient
                .PATCHAsync<UpdateEmployeePreferencesEndpoint, UpdateEmployeePreferencesRequest, EmptyResponse>(
                    updateReq);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UpdateEmployeePreferences_StaleToken_ReturnsPreconditionFailed()
    {
        var (_, employeeId) = await CreateEmployeeAsync();

        var updateReq = new UpdateEmployeePreferencesRequest
        {
            Id = employeeId,
            IfMatch = "\"999999\"",
            Preferences = new()
        };

        var adminClient = CreateIdempotentClient("\"999999\"");
        var (rsp, _) =
            await adminClient
                .PATCHAsync<UpdateEmployeePreferencesEndpoint, UpdateEmployeePreferencesRequest, EmptyResponse>(
                    updateReq);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task UpdateEmployeePreferences_NonExistingEmployee_ReturnsNotFound()
    {
        var updateReq = new UpdateEmployeePreferencesRequest
        {
            Id = Guid.NewGuid(),
            IfMatch = "\"12345\"",
            Preferences = new()
        };

        var adminClient = CreateIdempotentClient("\"12345\"");
        var (rsp, _) =
            await adminClient
                .PATCHAsync<UpdateEmployeePreferencesEndpoint, UpdateEmployeePreferencesRequest, EmptyResponse>(
                    updateReq);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}