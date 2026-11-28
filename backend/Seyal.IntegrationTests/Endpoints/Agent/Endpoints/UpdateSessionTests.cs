using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Agent;
using Seyal.Features.Agent.Endpoints;
using Seyal.Features.Common;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Agent.Endpoints;

public class UpdateSessionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task RenamesSessionSuccessfully()
    {
        var session = new AgentSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Title = "Old Title"
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AgentSessions.Add(session);
            await db.SaveChangesAsync();
        });

        var token = ConcurrencyTokenHelper.ToHeader(session.xmin);
        var client = CreateIdempotentClient(token);

        var (rsp, res) = await client.PATCHAsync<UpdateSessionEndpoint, UpdateSessionRequest, AgentSessionResponse>(
                             new()
                             {
                                 Id = session.Id,
                                 IfMatch = token,
                                 Title = "New Expected Title"
                             });

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(session.Id);
        res.Title.ShouldBe("New Expected Title");
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag!.Tag.Trim('"').ShouldBe(res.ConcurrencyToken);

        var updated = await FindEntityAsync<AgentSession>(session.Id);
        updated.ShouldNotBeNull();
        updated.Title.ShouldBe("New Expected Title");
    }

    [Fact]
    public async Task Returns412OnConcurrencyConflict()
    {
        var session = new AgentSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Title = "Old Title"
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AgentSessions.Add(session);
            await db.SaveChangesAsync();
        });

        var badToken = ConcurrencyTokenHelper.ToHeader(session.xmin + 10);
        var client = CreateIdempotentClient(badToken);

        var (rsp, _) = await client.PATCHAsync<UpdateSessionEndpoint, UpdateSessionRequest, ProblemDetails>(
                           new()
                           {
                               Id = session.Id,
                               IfMatch = badToken,
                               Title = "Won't Save"
                           });

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }
}