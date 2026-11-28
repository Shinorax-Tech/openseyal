using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Agent;
using Seyal.Features.Agent.Endpoints;
using Seyal.Features.Common;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Agent.Endpoints;

public class BatchDeleteSessionsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task ProcessesBatchAndReturnsMultiStatus()
    {
        var otherUserId = Guid.NewGuid();
        var otherEmployeeId = Guid.NewGuid();

        // Seed a valid "other" employee
        await ExecuteDbContextAsync(async db =>
        {
            var otherUser = new User
            {
                OrganizationId = DefaultOrganizationId,
                Id = otherUserId,
                ClerkId = $"other_clerk_{otherUserId:N}",
                Email = $"other_{otherUserId:N}@test.com",
                FirstName = "Other",
                LastName = "Employee"
            };
            db.Users.Add(otherUser);

            db.Employees.Add(
                new()
                {
                    Id = otherEmployeeId,
                    UserId = otherUser.Id,
                    OrganizationId = DefaultOrganizationId,
                    JoinedAt = DateOnly.FromDateTime(DateTime.UtcNow)
                });

            await db.SaveChangesAsync();
        });

        // Seed the sessions
        var sessionValid = new AgentSession { OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId };
        var sessionInvalid = new AgentSession { OrganizationId = DefaultOrganizationId, EmployeeId = otherEmployeeId };

        await ExecuteDbContextAsync(async db =>
        {
            await db.AgentSessions.AddRangeAsync(sessionValid, sessionInvalid);
            await db.SaveChangesAsync();
        });

        var request = new BatchDeleteSessionsRequest
        {
            Items =
            [
                new() { Id = sessionValid.Id, IfMatch = sessionValid.xmin.ToString() },
                new() { Id = sessionInvalid.Id, IfMatch = sessionInvalid.xmin.ToString() }
            ]
        };

        // Execute request
        var (rsp, result) = await CreateIdempotentClient()
                                .POSTAsync<BatchDeleteSessionsEndpoint, BatchDeleteSessionsRequest,
                                    BatchOperationResponse>(request);

        rsp.StatusCode.ShouldBe((HttpStatusCode)207);

        result.TotalProcessed.ShouldBe(2);

        result.Successful.Count.ShouldBe(1);
        result.Successful.First().Id.ShouldBe(sessionValid.Id);

        result.Failed.Count.ShouldBe(1);
        result.Failed.First().Status.ShouldBe(404);

        // Ensure soft deletion worked for the valid one
        (await FindEntityAsync<AgentSession>(sessionValid.Id, true))!.DeletedAt.ShouldNotBeNull();

        // Ensure invalid was left alone
        (await FindEntityAsync<AgentSession>(sessionInvalid.Id, true))!.DeletedAt.ShouldBeNull();
    }
}