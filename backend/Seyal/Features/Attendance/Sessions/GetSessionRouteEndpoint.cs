using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Sessions;

public class GetSessionRouteRequest
{
    public Guid SessionId { get; set; }
}

public class SessionRouteResponse
{
    public Guid SessionId { get; set; }
    public DateTime CheckIn { get; set; }
    public DateTime? CheckOut { get; set; }

    // Stored as [Longitude, Latitude] for GeoJSON compatibility
    public double[]? CheckInLocation { get; set; }
    public double[]? CheckOutLocation { get; set; }

    public List<RoutePingDto> Route { get; set; } = [];
}

public class RoutePingDto
{
    public double[] Coordinates { get; set; } = []; // [Lng, Lat]
    public double? AccuracyMeters { get; set; }
    public DateTime RecordedAt { get; set; }
}

public class GetSessionRouteEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetSessionRouteRequest, SessionRouteResponse>
{
    public override void Configure()
    {
        Get("attendance/sessions/{sessionId}/route");
        Group<AttendanceGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetSessionRouteRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var session = await dbContext.AttendanceSessions.AuthorizeScope(
                                         currentUser,
                                         AppPermissions.AttendanceRead,
                                         true,
                                         true)
                                     .AsNoTracking()
                                     .FirstOrDefaultAsync(
                                         s => s.Id == req.SessionId && s.OrganizationId == organizationId,
                                         ct);

        if (session == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var pings = session.RoutePings;

        var response = new SessionRouteResponse
        {
            SessionId = session.Id,
            CheckIn = session.CheckIn,
            CheckOut = session.CheckOut,
            CheckInLocation = session.CheckInLocation != null
                                  ? [session.CheckInLocation.X, session.CheckInLocation.Y]
                                  : null,
            CheckOutLocation = session.CheckOutLocation != null
                                   ? [session.CheckOutLocation.X, session.CheckOutLocation.Y]
                                   : null,
            Route = pings.Select(p => new RoutePingDto
            {
                Coordinates = [p.Lng, p.Lat],
                AccuracyMeters = p.AccuracyMeters,
                RecordedAt = p.RecordedAt
            }).ToList()
        };

        await Send.OkAsync(response, ct);
    }
}