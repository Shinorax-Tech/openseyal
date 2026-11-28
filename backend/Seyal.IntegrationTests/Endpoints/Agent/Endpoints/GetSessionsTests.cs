using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Features.Agent.Endpoints;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Agent.Endpoints;

public class GetSessionsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetSessions_ShouldReturnPaginatedList_ForCurrentUserOnly()
    {
        var client = CreateClient();
        var otherUserId = Guid.NewGuid();
        var otherEmployeeId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            // Add 2 sessions for the current user
            db.AgentSessions.Add(
                new() { OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Title = "Session 1" });
            db.AgentSessions.Add(
                new() { OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Title = "Session 2" });

            // Add secondary employee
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

            // Add 1 session for someone else
            db.AgentSessions.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = otherEmployeeId, Title = "Other Session"
                });

            await db.SaveChangesAsync();
        });

        var req = new GetSessionsRequest { Page = 1, PageSize = 10 };

        var (rsp, res) =
            await client.GETAsync<GetSessionsEndpoint, GetSessionsRequest, Paging<AgentSessionResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Count.ShouldBeGreaterThanOrEqualTo(2);

        res.Data.ShouldNotContain(s => s.Title == "Other Session");
        res.Data.ShouldContain(s => s.Title == "Session 1");
        res.Data.ShouldContain(s => s.Title == "Session 2");
        res.Data.Where(s => s.Title is "Session 1" or "Session 2")
           .ShouldAllBe(s => !string.IsNullOrEmpty(s.ConcurrencyToken));
    }
}