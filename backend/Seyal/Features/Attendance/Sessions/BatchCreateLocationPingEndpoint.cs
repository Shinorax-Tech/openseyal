using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.Sessions.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Sessions;

public class BatchCreateLocationPingRequest
{
    public List<LocationPingDto> Pings { get; set; } = [];
}

public class LocationPingDto
{
    public double Lat { get; set; }
    public double Lng { get; set; }
    public double? AccuracyMeters { get; set; }
    public DateTime RecordedAtUtc { get; set; }
}

public class BatchCreateLocationPingValidator : Validator<BatchCreateLocationPingRequest>
{
    public BatchCreateLocationPingValidator()
    {
        RuleFor(x => x.Pings).NotEmpty().WithMessage("At least one location ping is required.");

        RuleForEach(x => x.Pings).ChildRules(ping =>
        {
            ping.RuleFor(p => p.Lat).InclusiveBetween(-90, 90).WithMessage("Invalid Latitude.");
            ping.RuleFor(p => p.Lng).InclusiveBetween(-180, 180).WithMessage("Invalid Longitude.");
            ping.RuleFor(p => p.RecordedAtUtc).NotEmpty().WithMessage("RecordedAtUtc is required.");
        });
    }
}

public class BatchCreateLocationPingEndpoint(AppDbContext dbContext,
                                             ICurrentUserService currentUser,
                                             ILocationTelemetryService telemetryService)
    : Endpoint<BatchCreateLocationPingRequest>
{
    public override void Configure()
    {
        Post("attendance/sessions/me/locations/batch");
        Group<AttendanceGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(BatchCreateLocationPingRequest req, CancellationToken ct)
    {
        var employeeId = currentUser.EmployeeId!.Value;

        // Fetch the most recent session for this employee
        var recentSession = await dbContext.AttendanceSessions.AuthorizeScope(
                                               currentUser,
                                               "",
                                               true)
                                           .AsNoTracking()
                                           .Where(s => s.EmployeeId == employeeId)
                                           .OrderByDescending(s => s.CheckIn)
                                           .FirstOrDefaultAsync(ct);

        if (recentSession == null)
            throw new ApiException(404, "No attendance session found to attach these pings to.");

        var validPings = new List<RoutePingRecord>();

        foreach (var ping in req.Pings)
        {
            // Discard points recorded before Clock In
            if (ping.RecordedAtUtc < recentSession.CheckIn)
                continue;

            // Discard points recorded after Clock Out (Protects off-the-clock privacy in edge cases)
            if (recentSession.CheckOut.HasValue && ping.RecordedAtUtc > recentSession.CheckOut.Value)
                continue;

            validPings.Add(
                new()
                {
                    Lat = ping.Lat,
                    Lng = ping.Lng,
                    AccuracyMeters = ping.AccuracyMeters,
                    RecordedAt = ping.RecordedAtUtc
                });
        }

        if (validPings.Count > 0)
        {
            // Push directly to Redis buffer. Zero PostgreSQL writes!
            await telemetryService.TrackLocationPingsAsync(recentSession.Id, validPings);
        }

        await Send.OkAsync(cancellation: ct);
    }
}