using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Agent;
using Seyal.Features.Agent.Endpoints;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Agent.Endpoints;

public class CreateSessionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task CreateSession_ShouldReturnCreated_AndPersistToDatabase()
    {
        // Arrange - POST is a mutation, requires idempotency key
        var client = CreateIdempotentClient();

        // Act
        var (rsp, res) = await client.POSTAsync<CreateSessionEndpoint, AgentSessionResponse>();

        // Assert
        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.TotalTokens.ShouldBe(0);
        res.MessageCount.ShouldBe(0);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();

        // Verify Database
        var sessionInDb = await FindEntityAsync<AgentSession>(res.Id);
        sessionInDb.ShouldNotBeNull();
        sessionInDb.OrganizationId.ShouldBe(DefaultOrganizationId);
        sessionInDb.EmployeeId.ShouldBe(DefaultEmployeeId);
        sessionInDb.Title.ShouldBe("New Chat");
    }
}