using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Agent;
using Seyal.Features.Agent.Endpoints;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Agent.Endpoints;

public class DeleteSessionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeleteSession_ShouldSoftDeleteSession_WhenOwnedByCurrentUser()
    {
        var sessionId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            db.AgentSessions.Add(
                new()
                {
                    Id = sessionId,
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    Title = "To Be Deleted"
                });
            await db.SaveChangesAsync();
        });

        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<AgentSession>(sessionId));

        var req = new DeleteSessionRequest { Id = sessionId };

        var rsp = await client.DELETEAsync<DeleteSessionEndpoint, DeleteSessionRequest>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var sessionInDb = await FindEntityAsync<AgentSession>(sessionId);
        sessionInDb.ShouldBeNull();

        var softDeletedSession = await FindEntityAsync<AgentSession>(sessionId, true);
        softDeletedSession.ShouldNotBeNull();
        softDeletedSession.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task DeleteSession_ShouldReturnNotFound_WhenTryingToDeleteSomeoneElsesSession()
    {
        var otherSessionId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var otherEmployeeId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            // Seed secondary user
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
                    EmployeeId = otherEmployeeId // Valid foreign key
                });
            await db.SaveChangesAsync();
        });

        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<AgentSession>(otherSessionId));

        var req = new DeleteSessionRequest { Id = otherSessionId };

        var rsp = await client.DELETEAsync<DeleteSessionEndpoint, DeleteSessionRequest>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var notDeletedSession = await FindEntityAsync<AgentSession>(otherSessionId);
        notDeletedSession.ShouldNotBeNull();
    }
}