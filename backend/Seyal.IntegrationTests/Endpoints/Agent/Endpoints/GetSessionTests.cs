using System.Net;
using FastEndpoints;
using Seyal.Features.Agent.Endpoints;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Agent.Endpoints;

public class GetSessionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetSession_ShouldReturnSession_WhenOwnedByCurrentUser()
    {
        var client = CreateClient();
        var sessionId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            db.AgentSessions.Add(
                new()
                {
                    Id = sessionId,
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    Title = "Test Session",
                    Messages =
                    [
                        new() { Role = "user", Content = "Hello", CreatedAt = DateTime.UtcNow }
                    ]
                });
            await db.SaveChangesAsync();
        });

        var req = new GetSessionRequest { Id = sessionId };

        var (rsp, res) = await client.GETAsync<GetSessionEndpoint, GetSessionRequest, AgentSessionDetailResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(sessionId);
        res.Title.ShouldBe("Test Session");
        res.Messages.Count.ShouldBe(1);
    }

    [Fact]
    public async Task GetSession_ShouldReturnNotFound_WhenAccessingOtherEmployeesSession()
    {
        var client = CreateClient();
        var otherSessionId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var otherEmployeeId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            // Must create a valid user and employee to satisfy Foreign Key constraints
            db.Users.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    Id = otherUserId, ClerkId = $"c_{otherUserId:N}", Email = $"other_{otherUserId:N}@test.com",
                    FirstName = "Other", LastName = "User"
                });
            db.Employees.Add(
                new()
                {
                    Id = otherEmployeeId, UserId = otherUserId, OrganizationId = DefaultOrganizationId,
                    JoinedAt = DateOnly.FromDateTime(DateTime.UtcNow),
                    DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-20))
                });

            db.AgentSessions.Add(
                new()
                {
                    Id = otherSessionId,
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = otherEmployeeId, // Valid foreign key
                    Title = "Other Session"
                });
            await db.SaveChangesAsync();
        });

        var req = new GetSessionRequest { Id = otherSessionId };

        var (rsp, _) = await client.GETAsync<GetSessionEndpoint, GetSessionRequest, AgentSessionDetailResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}