using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Sessions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Sessions;

public class GetMySessionsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetMySessions_ReturnsOnlyOwnSessionsWithEnrichedEmployeeDetails()
    {
        var testDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(150));

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    Date = testDate,
                    CheckIn = testDate.ToDateTime(new(9, 0), DateTimeKind.Utc),
                    CheckOut = testDate.ToDateTime(new(17, 0), DateTimeKind.Utc),
                    TotalMinutes = 480
                });

            var otherUserId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = otherUserId,
                    ClerkId = $"c_{otherUserId:N}",
                    Email = $"other_sess_{otherUserId:N}@test.com",
                    FirstName = "Other",
                    LastName = "Emp",
                    OrganizationId = DefaultOrganizationId
                });
            var otherEmp = new Employee
            {
                UserId = otherUserId,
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
            db.Employees.Add(otherEmp);

            db.AttendanceSessions.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = otherEmp.Id,
                    Date = testDate,
                    CheckIn = testDate.ToDateTime(new(9, 0), DateTimeKind.Utc),
                    CheckOut = testDate.ToDateTime(new(17, 0), DateTimeKind.Utc),
                    TotalMinutes = 480
                });

            await db.SaveChangesAsync();
        });

        var req = new GetMySessionsRequest { Filter = $"Date={testDate:yyyy-MM-dd}" };
        var client = CreateClient();

        var (rsp, res) =
            await client.GETAsync<GetMySessionsEndpoint, GetMySessionsRequest, Paging<SessionResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);

        var mySession = res.Data.First();
        mySession.EmployeeId.ShouldBe(DefaultEmployeeId);
        mySession.EmployeeName.ShouldNotBeNullOrWhiteSpace();
        mySession.BranchId.ShouldBe(DefaultBranchId);
        mySession.BranchName.ShouldNotBeNull();
    }

    [Fact]
    public async Task GetMySessions_NoEmployeeId_ReturnsForbidden()
    {
        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-EmployeeId", "none"); });
        var req = new GetMySessionsRequest();

        var (rsp, _) = await client.GETAsync<GetMySessionsEndpoint, GetMySessionsRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}