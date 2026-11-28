using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.Sessions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Sessions;

public class GetSessionRouteTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetSessionRoute_OwnSession_ReturnsGeoJsonCoordinateOrderAndRoute()
    {
        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = new(2026, 8, 17),
            CheckIn = new(2026, 8, 17, 9, 0, 0, DateTimeKind.Utc),
            CheckOut = new(2026, 8, 17, 10, 0, 0, DateTimeKind.Utc),
            CheckInLocation = new(77.5946, 12.9716) { SRID = 4326 },
            CheckOutLocation = new(77.6000, 12.9800) { SRID = 4326 },
            RoutePings =
            [
                new()
                {
                    Lng = 77.595, Lat = 12.972, AccuracyMeters = 4,
                    RecordedAt = new(2026, 8, 17, 9, 5, 0, DateTimeKind.Utc)
                }
            ]
        };
        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(session);
            await db.SaveChangesAsync();
        });

        var client =
            CreateClient(c => c.DefaultRequestHeaders.TryAddWithoutValidation("X-Test-OmitPermissions", "true"));
        var (response, body) =
            await client.GETAsync<GetSessionRouteEndpoint, GetSessionRouteRequest, SessionRouteResponse>(
                new() { SessionId = session.Id });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.ShouldNotBeNull();
        body.CheckInLocation.ShouldBe([77.5946, 12.9716]);
        body.CheckOutLocation.ShouldBe([77.6000, 12.9800]);
        body.Route.Single().Coordinates.ShouldBe([77.595, 12.972]);
    }

    [Fact]
    public async Task GetSessionRoute_MissingOrCrossOrganizationSession_ReturnsNotFound()
    {
        var client = CreateClient();
        var (response, _) =
            await client.GETAsync<GetSessionRouteEndpoint, GetSessionRouteRequest, SessionRouteResponse>(
                new() { SessionId = Guid.NewGuid() });
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}